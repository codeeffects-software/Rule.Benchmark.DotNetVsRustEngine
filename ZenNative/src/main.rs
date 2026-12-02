//! GoRules ZEN Engine called natively from Rust, in-process: no .NET, no FFI, no per-call threading.
//! Same 100k orders (exported by `dotnet run -c Release -- export`), same decision file, same expression.
//! Run with: cargo run --release

use std::{fs, hint::black_box, path::Path, sync::Arc, time::Instant};
use zen_engine::model::DecisionContent;
use zen_engine::DecisionEngine;
use zen_expression::Variable;

const WARMUP: usize = 3;
const ITERATIONS: usize = 10;

fn main() {
    let root = Path::new(env!("CARGO_MANIFEST_DIR")).join("..");
    let decision_bytes = fs::read(root.join("CeVsZen/Rules/order-decision.json")).expect("order-decision.json");
    let orders_text = fs::read_to_string(root.join("data/orders.jsonl"))
        .expect("data/orders.jsonl: run `dotnet run -c Release -- export` in CeVsZen first");
    let expected: Vec<bool> = fs::read_to_string(root.join("data/expected.txt"))
        .expect("data/expected.txt")
        .lines()
        .map(|l| l.trim() == "1")
        .collect();

    let lines: Vec<&[u8]> = orders_text.lines().map(str::as_bytes).collect();
    let n = lines.len();
    assert_eq!(n, expected.len(), "orders and expected results differ in length");

    // The decision, loaded from the same JDM file the .NET benchmark uses, and precompiled
    let content: DecisionContent = serde_json::from_slice(&decision_bytes).expect("decision JSON");
    let engine = DecisionEngine::default();
    let mut decision = engine.create_decision(Arc::new(content)).expect("decision");
    decision.compile();

    // The expression, taken from that same file
    let jdm: serde_json::Value = serde_json::from_slice(&decision_bytes).unwrap();
    let expr_text = jdm["nodes"]
        .as_array()
        .unwrap()
        .iter()
        .find(|node| node["type"] == "expressionNode")
        .map(|node| node["content"]["expressions"][0]["value"].as_str().unwrap().to_string())
        .expect("expression node");
    let expression = zen_expression::compile_expression(&expr_text).expect("expression");

    let parsed: Vec<Variable> = lines.iter().map(|b| serde_json::from_slice(b).expect("order JSON")).collect();
    let rt = tokio::runtime::Builder::new_current_thread().build().unwrap();

    // ---- verify: every order, both paths, against CE's answers
    let mut hits = 0;
    let mut mismatches = 0;
    for i in 0..n {
        let response = rt.block_on(decision.evaluate(parsed[i].clone())).expect("evaluate");
        let d = serde_json::to_value(&response.result).unwrap()["match"] == serde_json::Value::Bool(true);
        let e = matches!(expression.evaluate(parsed[i].clone()).expect("expression"), Variable::Bool(true));
        if d {
            hits += 1;
        }
        if d != expected[i] || e != expected[i] {
            mismatches += 1;
            if mismatches <= 10 {
                println!("Mismatch on line {}: CE {}, decision {}, expression {}", i + 1, expected[i], d, e);
            }
        }
    }
    println!(
        "Verified {} orders: {} match ({:.1}%), {} mismatches.\n",
        n,
        hits,
        100.0 * hits as f64 / n as f64,
        mismatches
    );
    if mismatches > 0 {
        std::process::exit(1);
    }

    // ---- benchmark: one thread, time per single evaluation
    println!("{:<48} {:>12} {:>10} {:>12}", "Method (native Rust, one thread)", "Mean", "StdDev", "Min");

    bench("Decision, parse JSON each call", n, || {
        rt.block_on(async {
            for b in &lines {
                let v: Variable = serde_json::from_slice(b).unwrap();
                black_box(decision.evaluate(v).await.unwrap());
            }
        })
    });

    bench("Decision, pre-parsed input", n, || {
        rt.block_on(async {
            for v in &parsed {
                black_box(decision.evaluate(v.clone()).await.unwrap());
            }
        })
    });

    bench("Compiled expression, parse JSON each call", n, || {
        for b in &lines {
            let v: Variable = serde_json::from_slice(b).unwrap();
            black_box(expression.evaluate(v).unwrap());
        }
    });

    bench("Compiled expression, pre-parsed input", n, || {
        for v in &parsed {
            black_box(expression.evaluate(v.clone()).unwrap());
        }
    });

    bench("JSON parse only", n, || {
        for b in &lines {
            black_box(serde_json::from_slice::<Variable>(b).unwrap());
        }
    });
}

fn bench(name: &str, n: usize, mut pass: impl FnMut()) {
    for _ in 0..WARMUP {
        pass();
    }

    let mut per_eval = Vec::with_capacity(ITERATIONS);
    for _ in 0..ITERATIONS {
        let t = Instant::now();
        pass();
        per_eval.push(t.elapsed().as_nanos() as f64 / n as f64);
    }

    let mean = per_eval.iter().sum::<f64>() / ITERATIONS as f64;
    let sd = (per_eval.iter().map(|x| (x - mean).powi(2)).sum::<f64>() / ITERATIONS as f64).sqrt();
    let min = per_eval.iter().cloned().fold(f64::MAX, f64::min);

    println!("{:<48} {:>9.1} ns {:>7.1} ns {:>9.1} ns", name, mean, sd, min);
}

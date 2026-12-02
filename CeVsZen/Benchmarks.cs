using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using CodeEffects.Rule.Engine;
using GoRules.ZenEngine;

namespace CeVsZen;

// Each benchmark evaluates all 100k orders once. OperationsPerInvoke makes BenchmarkDotNet
// report the time and allocations per single evaluation.
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
[WarmupCount(3)]
[IterationCount(10)]
public class Benchmarks
{
	const int N = Data.Count;
	const string Key = "order.json";

	Order[] orders;
	JsonBuffer[] json;
	Evaluator<Order> ce;
	ZenEngine engine;
	ZenDecision decision;
	ZenExpression expression;

	[GlobalSetup]
	public void Setup()
	{
		orders = Data.Generate();
		json = orders.Select(o => new JsonBuffer(Data.ToJson(o))).ToArray();

		ce = Data.CreateCeEvaluator();

		var content = Data.DecisionContent();
		engine = new ZenEngine(new ZenLoader.Static(new Dictionary<string, JsonBuffer> { [Key] = content }), null);
		decision = engine.CreateDecision(content);
		expression = ZenExpression.Compile(Data.ZenExpressionText);

		// Quick agreement check on the first 1,000 orders; "verify" mode checks all 100k
		for (var i = 0; i < 1000; i++)
		{
			var c = ce.Evaluate(orders[i]);
			var z = Data.ZenResult(decision.Evaluate(json[i], null).GetAwaiter().GetResult().Result);
			if (c != z) throw new InvalidOperationException($"Engines disagree on order {orders[i].Id}: CE {c}, GoRules {z}");
		}
	}

	[GlobalCleanup]
	public void Cleanup()
	{
		expression?.Dispose();
		decision?.Dispose();
		engine?.Dispose();
	}

	// ---------------------------------------------------------------- one thread

	[Benchmark(Baseline = true, OperationsPerInvoke = N), BenchmarkCategory("1. Single thread")]
	public int CE_LiveObjects()
	{
		var hits = 0;
		for (var i = 0; i < N; i++) if (ce.Evaluate(orders[i])) hits++;
		return hits;
	}

	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("1. Single thread")]
	public async Task<int> Zen_Decision_SerializeEach()
	{
		var hits = 0;
		for (var i = 0; i < N; i++)
		{
			var r = await decision.Evaluate(new JsonBuffer(Data.ToJson(orders[i])), null);
			if (Data.ZenResult(r.Result)) hits++;
		}
		return hits;
	}

	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("1. Single thread")]
	public async Task<int> Zen_Decision_PreSerialized()
	{
		var hits = 0;
		for (var i = 0; i < N; i++)
		{
			var r = await decision.Evaluate(json[i], null);
			if (Data.ZenResult(r.Result)) hits++;
		}
		return hits;
	}

	// Not the decision engine: the expression alone, compiled, no graph. GoRules' fastest path.
	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("1. Single thread")]
	public int Zen_CompiledExpression_PreSerialized()
	{
		var hits = 0;
		for (var i = 0; i < N; i++) if (Data.ZenResult(expression.Evaluate(json[i]))) hits++;
		return hits;
	}

	// The cost of turning the objects into JSON, on its own
	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("1. Single thread")]
	public int SerializeOnly()
	{
		var bytes = 0;
		for (var i = 0; i < N; i++) bytes += Data.ToJson(orders[i]).Length;
		return bytes;
	}

	// ---------------------------------------------------------------- all cores
	// GoRules' batch call runs each request on its own worker thread inside Rust, so it is
	// compared with CE running across all cores, not with single-threaded CE.

	[Benchmark(Baseline = true, OperationsPerInvoke = N), BenchmarkCategory("2. All cores")]
	public int CE_LiveObjects_Parallel()
	{
		var hits = 0;
		Parallel.For(0, N, () => 0, (i, _, local) => ce.Evaluate(orders[i]) ? local + 1 : local, local => Interlocked.Add(ref hits, local));
		return hits;
	}

	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("2. All cores")]
	public async Task<int> Zen_Batch_SerializeEach()
	{
		var requests = new ZenBatchRequest[N];
		for (var i = 0; i < N; i++) requests[i] = new ZenBatchRequest(Key, new JsonBuffer(Data.ToJson(orders[i])));
		return CountBatch(await engine.EvaluateBatch(requests, null));
	}

	[Benchmark(OperationsPerInvoke = N), BenchmarkCategory("2. All cores")]
	public async Task<int> Zen_Batch_PreSerialized()
	{
		var requests = new ZenBatchRequest[N];
		for (var i = 0; i < N; i++) requests[i] = new ZenBatchRequest(Key, json[i]);
		return CountBatch(await engine.EvaluateBatch(requests, null));
	}

	static int CountBatch(ZenBatchResult[] results)
	{
		var hits = 0;
		foreach (var r in results)
		{
			if (!r.Success) throw new InvalidOperationException(r.Error);
			if (Data.ZenResult(r.Data.Result)) hits++;
		}
		return hits;
	}
}

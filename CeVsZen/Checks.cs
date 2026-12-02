using GoRules.ZenEngine;

namespace CeVsZen;

public static class Checks
{
	public static int Run()
	{
		var evaluator = Data.CreateCeEvaluator();

		Order Match() => new()
		{
			Id = 1, Total = 750m, Country = "US",
			Lines = { new() { Sku = "A-1", Quantity = 2, Price = 5m }, new() { Sku = "B-7", Quantity = 12, Price = 25m } },
			Tags = { "new", "priority" }
		};

		var cases = new (string Name, Order Order, bool Expected)[]
		{
			("matches every condition", Match(), true),
			("Total not over 500", With(Match(), o => o.Total = 500m), false),
			("Country not in list", With(Match(), o => o.Country = "MX"), false),
			("no line with Qty>=10 and Price>20", With(Match(), o => o.Lines[1].Price = 20m), false),
			("Tags lacks priority", With(Match(), o => o.Tags.Remove("priority")), false),
			("empty collections", With(Match(), o => { o.Lines.Clear(); o.Tags.Clear(); }), false),
		};

		var failed = 0;
		foreach (var (name, order, expected) in cases)
		{
			var actual = evaluator.Evaluate(order);
			if (actual != expected) failed++;
			Console.WriteLine($"{(actual == expected ? "OK  " : "FAIL")} {name}: expected {expected}, got {actual}");
		}

		Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} check(s) failed.");
		return failed == 0 ? 0 : 1;

		static Order With(Order o, Action<Order> change) { change(o); return o; }
	}

	// Both engines must give the same answer for every order before any timing counts
	public static async Task<int> Verify()
	{
		var orders = Data.Generate();
		var ce = Data.CreateCeEvaluator();

		using var engine = new ZenEngine(null, null);
		using var decision = engine.CreateDecision(Data.DecisionContent());
		using var expression = ZenExpression.Compile(Data.ZenExpressionText);

		int ceHits = 0, mismatches = 0;
		foreach (var o in orders)
		{
			var json = new JsonBuffer(Data.ToJson(o));
			var c = ce.Evaluate(o);
			var d = Data.ZenResult((await decision.Evaluate(json, null)).Result);
			var e = Data.ZenResult(expression.Evaluate(json));

			if (c) ceHits++;
			if (c != d || c != e)
			{
				if (++mismatches <= 10) Console.WriteLine($"Mismatch on order {o.Id}: CE {c}, decision {d}, expression {e}");
			}
		}

		Console.WriteLine($"Verified {orders.Length:N0} orders: {ceHits:N0} match ({100.0 * ceHits / orders.Length:F1}%), {mismatches} mismatches.");
		return mismatches == 0 ? 0 : 1;
	}

	// The same 100k orders, serialized exactly as the .NET benchmark serializes them, one per line,
	// with CE's answer for each, so the native Rust harness runs on identical input and is checked
	// against the same results.
	public static int Export()
	{
		var dir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "data"));
		Directory.CreateDirectory(dir);

		var orders = Data.Generate();
		var ce = Data.CreateCeEvaluator();

		using var json = new StreamWriter(Path.Combine(dir, "orders.jsonl"));
		using var expected = new StreamWriter(Path.Combine(dir, "expected.txt"));

		var hits = 0;
		foreach (var o in orders)
		{
			json.WriteLine(System.Text.Encoding.UTF8.GetString(Data.ToJson(o)));
			var c = ce.Evaluate(o);
			if (c) hits++;
			expected.WriteLine(c ? "1" : "0");
		}

		Console.WriteLine($"Exported {orders.Length:N0} orders ({hits:N0} match) to {dir}");
		return 0;
	}
}

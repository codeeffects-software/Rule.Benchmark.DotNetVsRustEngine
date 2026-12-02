using System.Text;
using System.Text.Json;
using CodeEffects.Rule.Engine;
using GoRules.ZenEngine;

namespace CeVsZen;

// Everything both engines share: the data set, the rules and the JSON settings.
public static class Data
{
	public const int Count = 100_000;
	public const int Seed = 42;

	// The expression inside Rules\order-decision.json, used alone for the compiled-expression case
	public const string ZenExpressionText =
		"total > 500 and country in ['US', 'CA'] and some(lines, #.quantity >= 10 and #.price > 20) and contains(tags, 'priority')";

	public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web); // camelCase

	static readonly string[] countries = { "US", "CA", "MX", "GB" };
	static readonly string[] tagPool = { "new", "priority", "gift", "wholesale", "returning", "promo" };

	public static string RulesFile(string name) => Path.Combine(AppContext.BaseDirectory, "Rules", name);

	public static Evaluator<Order> CreateCeEvaluator() => new(File.ReadAllText(RulesFile("order-rule.xml")));

	public static JsonBuffer DecisionContent() => new(File.ReadAllBytes(RulesFile("order-decision.json")));

	public static byte[] ToJson(Order o) => JsonSerializer.SerializeToUtf8Bytes(o, Json);

	// Reads {"match":true} or the bare "true" of a compiled expression
	public static bool ZenResult(JsonBuffer result) => result.Value.AsSpan().IndexOf("true"u8) >= 0;

	// 100k distinct orders, the same every run (fixed seed). About a fifth are built to match;
	// the rest are random and match by chance, for roughly 30% in all.
	public static Order[] Generate(int count = Count)
	{
		var r = new Random(Seed);
		var orders = new Order[count];

		for (var i = 0; i < count; i++)
		{
			var forceMatch = r.NextDouble() < 0.2;

			var o = new Order
			{
				Id = i + 1,
				Total = forceMatch ? 501 + r.Next(0, 1000) : Math.Round((decimal)(r.NextDouble() * 1500), 2),
				Country = forceMatch ? countries[r.Next(0, 2)] : countries[r.Next(0, countries.Length)]
			};

			var lineCount = r.Next(1, 21);
			for (var l = 0; l < lineCount; l++)
				o.Lines.Add(new OrderLine
				{
					Sku = "SKU-" + r.Next(1000, 9999),
					Quantity = r.Next(1, 16),
					Price = Math.Round((decimal)(r.NextDouble() * 50) + 1, 2)
				});

			var tagCount = r.Next(0, 6);
			for (var t = 0; t < tagCount; t++)
			{
				var tag = tagPool[r.Next(0, tagPool.Length)];
				if (!o.Tags.Contains(tag)) o.Tags.Add(tag);
			}

			if (forceMatch)
			{
				o.Lines[r.Next(0, o.Lines.Count)] = new OrderLine { Sku = "SKU-BULK", Quantity = 10 + r.Next(0, 6), Price = 21 + r.Next(0, 30) };
				if (!o.Tags.Contains("priority")) o.Tags.Add("priority");
			}

			orders[i] = o;
		}

		return orders;
	}
}

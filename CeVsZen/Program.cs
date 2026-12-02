using BenchmarkDotNet.Running;
using CeVsZen;

// dotnet run -c Release -- check    the six hand-made cases against the CE rule
// dotnet run -c Release -- verify   all 100k orders through CE, the GoRules decision and the compiled expression
// dotnet run -c Release -- export   writes ..\data\orders.jsonl and expected.txt for the native Rust harness
// dotnet run -c Release             the benchmark (runs verify first)

var mode = args.Length > 0 ? args[0].ToLowerInvariant() : "bench";

switch (mode)
{
	case "check": return Checks.Run();
	case "verify": return await Checks.Verify();
	case "export": return Checks.Export();
	default:
		if (await Checks.Verify() != 0) return 1;
		BenchmarkRunner.Run<Benchmarks>(args: args.Where(a => a.StartsWith("--")).ToArray());
		return 0;
}

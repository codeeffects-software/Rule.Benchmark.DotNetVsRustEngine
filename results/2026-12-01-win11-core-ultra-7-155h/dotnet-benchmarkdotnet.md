```

BenchmarkDotNet v0.15.8, Windows 11 (10.0.26200.9974/25H2/2025Update/HudsonValley2)
Intel Core Ultra 7 155H 3.80GHz, 1 CPU, 22 logical and 16 physical cores
.NET SDK 9.0.309
  [Host]     : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v3
  Job-YFEFPZ : .NET 8.0.34 (8.0.34, 8.0.3426.52217), X64 RyuJIT x86-64-v3

IterationCount=10  WarmupCount=3  

```
| Method                               | Categories       | Mean         | Error      | StdDev     | Ratio  | RatioSD | Gen0   | Gen1   | Allocated | Alloc Ratio |
|------------------------------------- |----------------- |-------------:|-----------:|-----------:|-------:|--------:|-------:|-------:|----------:|------------:|
| CE_LiveObjects                       | 1. Single thread |    309.27 ns |   9.135 ns |   4.778 ns |   1.00 |    0.02 | 0.0094 |      - |     118 B |        1.00 |
| Zen_Decision_SerializeEach           | 1. Single thread | 53,866.47 ns | 430.283 ns | 284.605 ns | 174.21 |    2.69 | 0.2100 |      - |    2736 B |       23.19 |
| Zen_Decision_PreSerialized           | 1. Single thread | 49,929.03 ns | 333.655 ns | 220.692 ns | 161.48 |    2.45 | 0.1400 |      - |    1805 B |       15.30 |
| Zen_CompiledExpression_PreSerialized | 1. Single thread |  9,316.45 ns |  65.965 ns |  34.501 ns |  30.13 |    0.45 | 0.0600 |      - |     808 B |        6.85 |
| SerializeOnly                        | 1. Single thread |  1,985.28 ns |  26.911 ns |  17.800 ns |   6.42 |    0.11 | 0.0700 |      - |     906 B |        7.68 |
|                                      |                  |              |            |            |        |         |        |        |           |             |
| CE_LiveObjects_Parallel              | 2. All cores     |     40.83 ns |   0.599 ns |   0.313 ns |   1.00 |    0.01 | 0.0095 | 0.0002 |     118 B |        1.00 |
| Zen_Batch_SerializeEach              | 2. All cores     |  6,740.84 ns | 160.940 ns |  95.773 ns | 165.09 |    2.53 | 0.0900 | 0.0700 |    1234 B |       10.46 |
| Zen_Batch_PreSerialized              | 2. All cores     |  4,212.02 ns | 165.941 ns |  98.749 ns | 103.16 |    2.42 | 0.0200 | 0.0100 |     304 B |        2.58 |

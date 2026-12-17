# Performance test report

## Local public route baseline

The .NET 10 Release build ran the ASP.NET Core in-process HTTP test host on Windows with local SQL Server Express 16 and the disposable development seed. After a warm-up request to each route, eight concurrent workers made 12 requests each. All 96 timed responses succeeded. Measurements include application and database work and HTTP response buffering within the test host.

| Route | Samples per run | Initial p95 | Release regression p95 |
| --- | ---: | ---: | ---: |
| `/discover` | 32 | 70.82 ms | 60.11 ms |
| `/book/glow-studio` | 32 | 84.59 ms | 93.73 ms |
| `/health/ready` | 32 | 25.75 ms | 12.45 ms |

Reproduce with the .NET 10 CLI from the repository root and a disposable SQL test fixture.

```powershell
dotnet build SalonMitra.sln -c Release
dotnet vstest tests/SalonMitra.IntegrationTests/bin/Release/net10.0/SalonMitra.IntegrationTests.dll /TestCaseFilter:FullyQualifiedName~PerformanceTests /Logger:trx /ResultsDirectory:artifacts/performance
```

Evidence comes from `artifacts/booking-targeted/` and `artifacts/booking-final-regression/IntegrationTests/`. The small seeded workload provides a local comparison point. Staging measurements still need representative tenant and transaction volumes, a published host with network latency, a browser for mobile LCP and responsiveness, and timed reception billing sessions. Monthly availability requires monitoring the deployed environment.

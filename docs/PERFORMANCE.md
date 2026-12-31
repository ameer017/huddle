# Performance baselines

These numbers are in-process API checks from `apps/api/API.Tests/Performance/BaselinePerformanceTests.cs`. They use `WebApplicationFactory`, a temporary SQLite file, and local Compose Redis. They are a development baseline, not a production SLA.

Recorded on 31 December 2026 from a local Release run:

| Path | Samples | Median | p95 | Max |
| --- | --- | --- | --- | --- |
| `GET /api/rooms` | 20 | 9.3 ms | 37.3 ms | 37.8 ms |
| `GET /api/presence` | 20 | 17.8 ms | 27.3 ms | 39.4 ms |
| Room chat send to receive | 20 | 68.5 ms | 120.4 ms | 173.6 ms |
| Quick-match pair formation | 5 | 241.4 ms | 436.8 ms | 436.8 ms |

The tests fail only on generous ceilings so CI stays stable: lobby and chat p95 under 2 seconds, matchmaking pair p95 under 12 seconds.

Run the checks with:

```bash
dotnet test apps/api/API.Tests/API.Tests.csproj --configuration Release --filter FullyQualifiedName~BaselinePerformanceTests --logger "console;verbosity=detailed"
```

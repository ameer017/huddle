# Performance baselines

These numbers are in-process API checks from `apps/api/API.Tests/Performance/BaselinePerformanceTests.cs`. They use `WebApplicationFactory`, a temporary SQLite file, and local Compose Redis. They are a development baseline, not a production SLA.

Recorded on 31 December 2026 from a local Release run:

| Path | Samples | Median | p95 | Max |
| --- | --- | --- | --- | --- |
| `GET /api/rooms` | 20 | 8.7 ms | 49.9 ms | 64.7 ms |
| `GET /api/presence` | 20 | 21.1 ms | 37.3 ms | 41.7 ms |
| Room chat send to receive | 20 | 64.2 ms | 100.3 ms | 286.7 ms |
| Quick-match pair formation | 20 | 226.6 ms | 493.4 ms | 1042.0 ms |

Matchmaking samples include the ticket poll loop, which waits 50 ms between `GET /api/matchmaking/tickets/current` checks. CI does not rewrite this table. The tests fail only on generous ceilings so CI stays stable: lobby and chat p95 under 2 seconds, matchmaking pair p95 under 12 seconds.

Run the checks with:

```bash
dotnet test apps/api/API.Tests/API.Tests.csproj --configuration Release --filter FullyQualifiedName~BaselinePerformanceTests --logger "console;verbosity=detailed"
```

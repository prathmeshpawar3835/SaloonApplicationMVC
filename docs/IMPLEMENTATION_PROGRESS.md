# Implementation progress

## Phase 0 checkpoint

Original source at `f619e6ce630db4fe334e5d0b8e3ef138bd4ac60e`, branch `NewUIAndAI_Implementation`, with a clean tracked working tree at intake. No application source changes were used to establish the baseline. Existing databases were not migrated, reset or queried for customer data. The suites create disposable databases with randomized names and manage their teardown.

| Evidence | Baseline result |
| --- | --- |
| Release solution build | Passed on `9.0.320` with seven pre-existing compiler warnings and zero errors. The initial in-sandbox restore failed `NU1301` because Windows TLS could not acquire credentials. The successful restore/build followed an execution retry. |
| Unit | 33 passed, 0 failed, 0 skipped. VSTest results in `artifacts/phase0-unit/`. |
| Integration and Security | From the original `f619e6c` archive and real SQL Server, Integration 130 passed and Security 5 passed, with zero failures and skips. TRX in `artifacts/phase0-source/artifacts/phase0-tests/`. The earlier sandboxed run failed at SQL TLS fixture startup and is retained separately under `artifacts/phase0-sql/`. |
| UI | 16 passed, 0 failed, 0 skipped with Playwright/Edge and disposable SQL Server database. VSTest results in `artifacts/phase0-ui/`. |
| NuGet audit | One high advisory in Web, transitive Newtonsoft.Json `11.0.1`. See the security audit. |
| Local SQL | Server version query succeeded on Express `16.0.1000.6`. Checked-in EF model and four migrations reviewed. No production data accessed. |

An exit-zero command without discovered test output or a result file is not counted as a run. Use VSTest output and TRX counters to verify the test baseline. Commands below assume the workspace root and existing .NET 9 prerequisites. The production runtime upgrade is tracked separately.

```powershell
dotnet build SalonMitra.sln -c Release --nologo
dotnet vstest tests/SalonMitra.UnitTests/bin/Release/net9.0/SalonMitra.UnitTests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-unit
dotnet vstest tests/SalonMitra.IntegrationTests/bin/Release/net9.0/SalonMitra.IntegrationTests.dll tests/SalonMitra.SecurityTests/bin/Release/net9.0/SalonMitra.SecurityTests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-sql
dotnet vstest tests/SalonMitra.UITests/bin/Release/net9.0/SalonMitra.UITests.dll /Logger:trx /ResultsDirectory:artifacts/phase0-ui
dotnet list SalonMitra.sln package --vulnerable --include-transitive
```

The fixture defaults to local `.\SQLEXPRESS` and installed Edge. Use `SALONMITRA_TEST_SERVER` only with an isolated test server. UI can use `SALONMITRA_UI_CHANNEL` to select an installed compatible browser.

The initial audit documents were copied to `artifacts/phase0-docs-checkpoint.zip` before the first source edits. The Git commit above is the source recovery point. The original solution was rebuilt from `artifacts/phase0-source/` for the SQL baseline comparison and again produced seven original warnings and zero errors. Phase 0 baseline finished with 184 passing cases across the four suites.

## First implementation slice

- `SalonMitra.Web.csproj` pins Hangfire's transitive Newtonsoft.Json dependency to `13.0.3`, above the advisory's patched floor `13.0.1`.
- `MediaController.cs` sends `private,no-store` for customer profiles and same-salon staff media previews, while public storefront images retain their cache lifetime and validators. Existing media authorization and routes are preserved.
- `ShopTests.cs` extends the HTTP media regression to cover private preview, own-profile and public conditional requests. The regression passed with SQL Server.
- `SalonMitra.UITests.csproj` pins the test-only `System.Formats.Asn1` dependency to `9.0.11`. The final NuGet transitive scan reported zero advisories across all eight projects for the current sources.
- Release build after all source changes passed with the same seven original warnings and zero errors. The full application regression on the patched Web build passed **184 tests** (33 Unit, 130 Integration, 5 Security and 16 UI), with no failures or skips. After its test-only package pin, all four Playwright storefront cases passed on the final binary, including checkout and disposable SQL Server teardown. Evidence in `artifacts/phase1-unit/` and the upgraded-build TRX files in `artifacts/phase0-tests/`.
- `artifacts/phase1-slice.patch` is a patch containing the four source/test files in this slice. There is no model change or migration in this slice.

## Resume point

Audit files under `docs/` preserve the original module/permission/entitlement mappings and report catalogue. The next high-priority implementation gate is the .NET 10 SDK and Visual Studio 2026 Community or a supported CLI workflow, followed by EF/Identity/hosting compatibility verification. Continue security and feature work using the [roadmap](IMPLEMENTATION_ROADMAP.md). No production deployment, production database action or provider activation was executed.

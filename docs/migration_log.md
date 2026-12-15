# Migration log

Package and platform changes of phase 2, one row per commit. Versions are the newest stable ones that
support the target at the time of the change. Licences were checked for every new major version.

| Commit subject | Package | Old version | New version | Target | Licence | Notes |
|---|---|---|---|---|---|---|
| build(deps): update JetBrains.Annotations to 2026.2.0 | JetBrains.Annotations | 11.1.0 | 2026.2.0 | net48 | MIT, unchanged | Attributes only (`[UsedImplicitly]`, `[NotNull]`); no code change |
| build(deps): update System.Data.SQLite.Core to 1.0.119 | System.Data.SQLite.Core | 1.0.108 | 1.0.119 | net48 | Public domain (sqlite.org/copyright), unchanged | Native `SQLite.Interop.dll` 1.0.119.0 still copied to `x86/` and `x64/`; no code change |
| build(deps): update NHibernate to 5.7.1 with FluentNHibernate 3.5.0 | NHibernate; FluentNHibernate; Iesi.Collections | 4.1.1.4000; 2.0.3; 4.0.2 | 5.7.1; 3.5.0; 4.1.1 | net48 | LGPL-2.1-only, unchanged (existing dependency, removed in phase 4); BSD-3-Clause, unchanged; Iesi unchanged | Fixes GHSA-fg4q-ccq8-3r5q. Needed first: keep the shared session factory open (`f7271f9`). Removed the unused `ColorUserType`, which does not implement the NHibernate 5 `IUserType`. Removed the hand-written binding redirects to the old versions from `App.config`; the SDK generates them. `QueryOver.Fetch` is obsolete in NHibernate 5 (7 warnings); the code goes in phase 4 |
| refactor(ui): replace dot-net-transitions with a timer animation | dot-net-transitions | 1.2.1 | removed | net48 | MIT (no longer used) | The package supports .NET Framework only. `EaseAnimation` (WinForms timer, ease in and out) animates the tab highlight and the password window fade-in; tests in `EaseAnimationTests` |
| build: move to .NET 10 | (platform) | net48 | net10.0-windows | all projects | n/a | System.Resources.Extensions removed (part of the shared framework on .NET 10, NU1510); Microsoft.CodeAnalysis.CSharp 5.13.0 (MIT) added to the tests, because CodeDom cannot compile on .NET 10; App.config removed |

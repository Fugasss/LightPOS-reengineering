# Migration log

Package and platform changes of phase 2, one row per commit. Versions are the newest stable ones that
support the target at the time of the change. Licences were checked for every new major version.

| Commit subject | Package | Old version | New version | Target | Licence | Notes |
|---|---|---|---|---|---|---|
| build(deps): update JetBrains.Annotations to 2026.2.0 | JetBrains.Annotations | 11.1.0 | 2026.2.0 | net48 | MIT, unchanged | Attributes only (`[UsedImplicitly]`, `[NotNull]`); no code change |

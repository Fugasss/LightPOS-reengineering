# ADR 002: .NET 10

## Context

The application targets .NET Framework 4.5 (4.8 since phase 0). Current versions of EF Core, the test tools and the analyzers target modern .NET.

## Options

1. .NET 10, long-term support until November 2028.
2. .NET 11, standard-term support, newer but supported for a shorter time.

## Decision

.NET 10 with its default C# version. The SDK is pinned in `global.json` (`10.0.301` at first, `10.0.405` since phase 10, roll forward to the latest feature band).

## Consequences

- WinForms on .NET 10 changes the default font and high-DPI handling; phase 2.7 sets both explicitly.
- `BinaryFormatter` is gone, so S1 had to be fixed first (phase 2.1).
- `dot-net-transitions` supports .NET Framework only and is replaced (phase 2.6).
- Visual Studio 2022 MSBuild (17.14) cannot load the .NET 10 SDK; SDK-style projects are built with the `dotnet` CLI.
- The SDK fixes the runtime that the self-contained release bundles. Pinning it means the runtime
  ages with it: `10.0.301` carried runtime 10.0.9 past seven security releases (S9). Dependabot
  proposes SDK updates, and `scripts/check-dotnet-runtime.ps1` fails the `security` job when the
  pinned SDK or the runtime image misses a security release.

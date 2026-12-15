# LightPOS re-engineering

This is a fork of [NickAcPT/LightPOS](https://github.com/NickAcPT/LightPOS) (MIT),
re-engineered for the course SFT7303 *Software Development Management and Reengineering*.
The goal is a maintainable, tested and automatically released point-of-sale application,
reached by upgrading the 2018 code in stages instead of rewriting it.

**Status:** set-up. The application is still the legacy version described in the original README below.
The legacy state is tagged `v0-legacy-baseline`.

This application is not for real sales. Card payments and receipt printing will be simulated and labelled as mocks.

## Key changes

The detailed list of changes is in [CHANGELOG.md](CHANGELOG.md).

| Area | Change |
|---|---|
| Build | A clean clone builds with one command. The UI library is part of the repository, all projects target .NET Framework 4.8, and the LibZ packaging step is gone. |
| Quality | The baseline is measured with pinned tools (`scripts/metrics.ps1`, results in `docs/evidence/baseline/summary.md`). |
| Development | Commit messages are checked by a `commit-msg` hook that rejects attribution trailers. Enable it with `git config core.hooksPath .githooks`. |

## Building

Requirements: Windows, Visual Studio 2022 or its Build Tools with the .NET desktop build tools and the .NET Framework 4.8 targeting pack.

```powershell
& "$(& "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -find MSBuild\**\Bin\MSBuild.exe)" LightPOS.sln -restore -p:RestorePackagesConfig=true -p:Configuration=Release
```

Start `LightPOS\bin\Release\LightPOS.exe`. It creates `POS.db` and `nh.config` in the current working directory. On the first start it asks for an administrator account.

The "Compiling" section of the original README below describes the 2018 process and no longer applies.

---

*The original README follows.*

<img src="https://i.imgur.com/JYXeSag.png" width="150px"></img>

# LightPOS (.NET Framework 4.0)
A simple Point-Of-Sale app made in C# with WinForms.

Using ModernUIDoneRight by NickAc.

**Please don't use this in a real environment! The laws in your country may not allow it!**

## Why did I create this?
Simple. A long time ago, I made an app called NickPOS (bad naming) using C# (I went from Java to C#) which I developed on my free-time (I'm a student). As time evolved, so did the app.

And if you look through the code, you'll find some beginner mistakes (using wrong naming conventions; unoptimized code; you name it)!
So, I created this project to try new things ([Fluent] NHibernate).

## Compiling
After you've downloaded/cloned this repo, open the solution on Visual Studio (preferably VS 2017).

Then get LibZ (used to compress dependencies) in [this](https://github.com/MiloszKrajewski/LibZ/releases) link (get the one that contains tool on the file name).

After doing that, let NuGet download the dependencies. When completed, place the libz.exe file on the Release folder(bin\Release).

Change the configuration to Release and ask Visual Studio to compile.

The final files you should copy:
- LightPOS.exe
- LightPOS.exe.config
- dependencies.libz
- x86 ($project-root$\packages\System.Data.SQLite.Core.$version$\build\net40)
- x64 ($project-root$\packages\System.Data.SQLite.Core.$version$\build\net40)

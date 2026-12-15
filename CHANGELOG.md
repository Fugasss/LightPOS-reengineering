# Changelog

All notable changes to this fork are documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
Releases will follow the version scheme `<major.minor>.<build>` once automated releases exist.

The legacy state of the application is tagged `v0-legacy-baseline`
(upstream `NickAcPT/LightPOS` commit `8ed918fe06579fa564d6734da6a2cc1c0992d2cb`, 2018-09-18).

## [Unreleased]

### Added

- `.githooks/commit-msg`: rejects commit messages that contain co-author trailers,
  tool signatures or session links. Enable it once per clone with
  `git config core.hooksPath .githooks`.
- `.claude/settings.json`: switches off commit and pull request attribution
  for Claude Code, which is used as a development assistant in this project.
- `README.md`: a section about the re-engineering, above the original text.
- This changelog.
- `docs/REENGINEERING_PLAN.md`: the phases of the re-engineering and their acceptance checks.
- `docs/PROGRESS.md`: the checklist of all phases and steps, with notes on deviations.
- `docs/governance.md`: stakeholders, SDLC choice, backlog, effort estimates,
  the schedule up to the deadline of 2026-12-18, responsibilities, change control
  and risk register.
- `docs/evidence/governance/code-size.txt`: raw output behind the code size figures.
- `external/ModernUIDoneRight/`: the UI library by NickAc (MIT), vendored as source
  from commit `29ee8f1`. Upstream LightPOS referenced a DLL outside its repository,
  so a clean clone could not build.

### Changed

- `.gitattributes`: files in `.githooks/` keep LF line endings, so that the
  hook runs under the POSIX shell that Git for Windows uses.
- `.gitignore`: ignores the personal `.claude/settings.local.json`.

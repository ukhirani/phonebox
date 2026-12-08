# SKILLS_REQUIREMENT

Fork of `ersinkoc/phonebox`. My work lives on branch `feat/m3-expressive-ui` in this fork (written during the Windows → Omarchy migration, 2026-12-08).

## Claude skills used (user-level, install on the new machine)
- `grilling`, `impeccable`
- Slash commands used: `/impeccable`, `/x`
- MCP servers used in sessions: inspo (UI references), a browser tool, terminal

## Toolchain
- Android: Gradle Kotlin DSL (`android/build.gradle.kts`), JDK 17+, Android SDK, `adb` for installing to the phone.

## Files not in git that you must recreate
| File | How |
|---|---|
| `android/local.properties` | `sdk.dir=/path/to/Android/Sdk` (Android Studio writes it automatically) |

## Setup
```bash
git clone https://github.com/ukhirani/phonebox && cd phonebox
git switch feat/m3-expressive-ui
git remote add upstream https://github.com/ersinkoc/phonebox
```

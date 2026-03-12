# Chrome Policies and Command-Line Switches

This repository contains:

- `chrome-settings-net/ChromeSettingsNet`: a WinForms app for managing Chrome enterprise policies and the `G_CHROME_CMDLINE_OPT` environment variable
- `docs/chromium-command-line-switches.md`: the generated Chromium command-line switch catalog bundled with the app
- `docs/archive/chrome-policies.reg`: an archived registry-based policy baseline

The preset and switch work in this repo is intentionally source-driven. It does not trust random Chromium flag dumps or privacy tweak blog posts by default.

## What The App Does

The app is built around two managed configuration surfaces:

- Chrome enterprise policies
- the `G_CHROME_CMDLINE_OPT` environment variable

It lets you:

- inspect current `G_CHROME_CMDLINE_OPT` values for the process, user, and machine scopes
- edit and validate a draft `G_CHROME_CMDLINE_OPT` value against the bundled official-source Chromium switch catalog
- flag parse issues, unknown switches, and a small built-in set of risky switches
- apply shared privacy levels from the `Policies` tab and the `Command Line` tab
- manage Chrome policy drafts for either `CurrentUser` or `LocalMachine`
- apply changes, then undo or redo them from persistent history
- create automatic `.reg` backups before apply operations
- export or import full app presets as JSON
- export `.reg` output for managed policies and environment changes
- view built-in preset details and the bundled switch catalog from the UI

## Operational Notes

- The app requires administrator rights at startup by design. If elevation is declined, it exits.
- The policy editor can target either `HKCU\SOFTWARE\Policies\Google\Chrome` or `HKLM\SOFTWARE\Policies\Google\Chrome`.
- Command-line diagnostics show process, user, and machine values, but apply and export logic for `G_CHROME_CMDLINE_OPT` target the user environment variable.
- Apply operations create a backup `.reg` file and add an entry to persistent undo and redo history.
- App data is stored under `%LOCALAPPDATA%\ChromeSettingsNet`, including `Data`, `Backups`, `Presets`, and `history.json`.

## Official Chromium Switch Catalog

The app ships with a generated command-line switch catalog extracted from official Chromium source modules at `HEAD`.

Primary source root:

- <https://chromium.googlesource.com/chromium/src/+/HEAD>

The catalog is generated from official switch definition modules such as:

- `chrome/common`
- `content/public/common`
- `components/metrics`
- `components/variations`
- `ash/constants`
- `base`
- `gpu/config`
- `media/base`
- `services/network/public/cpp`
- `ui/gl`
- and other switch-bearing source modules bundled in the app catalog

This matters because many switch lists on the web are stale, incomplete, or include removed flags. The repo only treats a command-line switch as curated preset material when it is present in the bundled official-source switch catalog.

Full generated documentation:

- [Chromium command-line switch catalog](docs/chromium-command-line-switches.md)

That document includes:

- the official source modules used for extraction
- the verified built-in command-line presets
- the full current switch list bundled with the app
- source links back to Chromium for each documented switch

In the app itself, the catalog is exposed through the `View Switch Catalog` details window on the `Command Line` tab.

## Shared Privacy Ladder

The app exposes the same 4 privacy levels in both the `Policies` tab and the `Command Line` tab:

- `Privacy Balanced`
- `Privacy Strict`
- `Privacy Paranoid`
- `Privacy Extreme`

These are shared by stable preset ids, not just by display text. That means:

- both tabs use the same level names and order
- both tabs are expected to expose all 4 levels
- selecting a level rewrites the managed preset scope to that exact level
- reset behavior is separate from the 4-level ladder

The `Policies` tab clears the policy keys managed by the built-in privacy ladder, then applies the selected level to the draft policy state.  
The `Command Line` tab removes the command-line args managed by the built-in ladder, then adds the selected level's args while preserving unrelated user-supplied tokens in the draft command line.

## How The 4 Levels Differ

The levels are intended to be meaningfully different rather than cosmetic relabels.

### Privacy Balanced

Focus:

- turn off obvious telemetry and reporting noise
- suppress search suggestions, spellcheck uploads, Translate offers, and promo surfaces
- reduce background networking without making the browser feel stripped down

Typical examples:

- `SearchSuggestEnabled = false`
- `SpellCheckServiceEnabled = false`
- `TranslateEnabled = false`
- `MetricsReportingEnabled = 0`
- `--disable-background-networking`
- `--disable-domain-reliability`

### Privacy Strict

Focus:

- keep the `Balanced` baseline
- add stronger suppression of Google-facing UI surfaces
- lock down more remote-access related features
- turn off more payment, side-search, and cloud-upload related behavior

Typical examples:

- `BlockThirdPartyCookies = true`
- `GoogleSearchSidePanelEnabled = false`
- `PaymentMethodQueryEnabled = false`
- `RemoteAccessHostAllow* = 0`
- `--disable-component-extensions-with-background-pages`
- `--disable-default-apps`
- `--disable-default-browser-promo`

### Privacy Paranoid

Focus:

- keep the `Strict` baseline
- disable more browser sign-in and AI-adjacent feature surfaces
- suppress more assistant, Lens, and AI workflow entry points
- reduce more optional data-sharing and discovery features

Typical examples:

- `BrowserSignin = 0`
- `GenAiDefaultSettings = 2`
- `DevToolsGenAiSettings = 2`
- `AIModeSettings = 1`
- `LensDesktopNTPSearchEnabled = false`
- `--disable-breakpad`

### Privacy Extreme

Focus:

- keep the `Paranoid` baseline
- deny more prompts by default
- disable more convenience features that exchange or retain sensitive data
- shut down Privacy Sandbox and more assistant or Gemini surfaces
- act as the strongest built-in profile without deliberately weakening core browser safety or update behavior

Typical examples:

- `DefaultNotificationsSetting = 2`
- `DefaultGeolocationSetting = 2`
- `AutofillAddressEnabled = false`
- `AutofillCreditCardEnabled = false`
- `PasswordManagerEnabled = false`
- `PasswordLeakDetectionEnabled = false`
- `PrivacySandboxPromptEnabled = false`
- `PrivacySandboxAdTopicsEnabled = false`
- `PrivacySandboxAdMeasurementEnabled = false`
- `PrivacySandboxSiteEnabledAdsEnabled = false`
- `GeminiSettings = 1`
- `BuiltInAIAPIsEnabled = false`
- `--disable-notifications`
- `--disable-speech-synthesis-api`

## Why `Extreme` Stops Short Of A Nuclear Mode

The repo distinguishes between:

- privacy or annoyance reduction
- disabling core browser security or update behavior

That distinction is deliberate.

`Extreme` is intentionally aggressive on:

- sign-in surfaces
- prompts
- suggestions
- Privacy Sandbox
- AI and assistant features
- notifications
- geolocation
- autofill and password conveniences
- cloud and reporting helpers

But it does not currently aim to be a mode that disables every system that might touch the network. In particular, the built-in `Extreme` command-line profile avoids carrying forward `--disable-component-update` as a recommended default, because that crosses from privacy hardening into potentially unsafe browser staleness.

## Built-In Command-Line Preset Policy

The curated command-line preset set is intentionally conservative relative to all switches that may exist in Chromium.

Current curated switch examples include:

- `--disable-background-networking`
- `--disable-domain-reliability`
- `--metrics-recording-only`
- `--no-first-run`
- `--no-pings`
- `--no-service-autorun`
- `--disable-component-extensions-with-background-pages`
- `--disable-default-apps`
- `--no-default-browser-check`
- `--disable-default-browser-promo`
- `--disable-speech-api`
- `--disable-breakpad`
- `--disable-speech-synthesis-api`
- `--disable-notifications`

These are included because they are present in the current official-source switch catalog and fit the privacy or annoyance-reduction goals of the ladder.

Switches are not curated by default when they are missing from the bundled official-source catalog, too vague or fragile for a built-in preset, or mainly weaken browser safety rather than reducing tracking or noise.

## Policy-Side `Extreme` Rationale

The stronger `Extreme` policy tier focuses on areas that directly map to user-visible privacy, annoyance, and tracking surfaces:

- search and omnibox suggestion surfaces
- browser sign-in and interception surfaces
- generative AI and assistant surfaces
- Lens and side-panel search surfaces
- Privacy Sandbox surfaces
- notification prompts and push
- geolocation prompts
- autofill and password-manager convenience features
- cloud upload and reporting features
- remote-access helper features

Examples of policy families used for that tier:

- sign-in: `BrowserSignin`, `SigninAllowed`, `SigninInterceptionEnabled`
- suggestions and side panels: `SearchSuggestEnabled`, `GoogleSearchSidePanelEnabled`, `SideSearchEnabled`
- AI and assistant features: `GenAiDefaultSettings`, `DevToolsGenAiSettings`, `AIModeSettings`, `GeminiSettings`, `BuiltInAIAPIsEnabled`
- Privacy Sandbox: `PrivacySandboxPromptEnabled`, `PrivacySandboxAdTopicsEnabled`, `PrivacySandboxAdMeasurementEnabled`, `PrivacySandboxSiteEnabledAdsEnabled`
- prompt-deny defaults: `DefaultNotificationsSetting`, `DefaultGeolocationSetting`
- autofill and passwords: `AutofillAddressEnabled`, `AutofillCreditCardEnabled`, `PasswordManagerEnabled`, `PasswordLeakDetectionEnabled`

## Source Policy And External Research

The repo uses a strict sourcing rule for built-in presets:

1. Official Chromium sources decide whether a command-line switch is currently real.
2. Official Chrome Enterprise policy docs and the bundled policy snapshot decide whether a policy is currently real and supported.
3. Community discussion can help prioritize what users want to suppress, but community posts alone are not enough to admit a setting into the curated built-in levels.

Official references used for the current privacy ladder include:

- Chromium source root: <https://chromium.googlesource.com/chromium/src/+/HEAD>
- Chrome Enterprise policy list: <https://chromeenterprise.google/policies>
- URL pattern docs: <https://chromeenterprise.google/policies/url-patterns>
- Default notifications policy: <https://chromeenterprise.google/policies/default-notifications-setting/>
- Default geolocation policy: <https://chromeenterprise.google/policies/default-geolocation-setting/>
- Autofill address policy: <https://chromeenterprise.google/policies/autofill-address-enabled/>
- Autofill credit card policy: <https://chromeenterprise.google/policies/autofill-credit-card-enabled/>
- Password leak detection policy: <https://chromeenterprise.google/policies/password-leak-detection-enabled/>
- Browser sign-in policy: <https://chromeenterprise.google/policies/browser-signin/>
- Sign-in allowed policy: <https://chromeenterprise.google/policies/signin-allowed/>
- Privacy Sandbox prompt policy: <https://chromeenterprise.google/policies/privacy-sandbox-prompt-enabled/>

Community discussions that helped prioritize common admin and privacy-user pain points include:

- <https://www.reddit.com/r/privacy/comments/l1gdcg>
- <https://www.reddit.com/r/privacy/comments/l1xz0k>
- <https://www.reddit.com/r/sysadmin/comments/15rua3u>
- <https://www.reddit.com/r/k12sysadmin/comments/16irsbi>

Those discussions influenced prioritization around suggestions, sign-in surfaces, notifications, geolocation prompts, Privacy Sandbox, AI or Gemini surfaces, and background reporting. They were not treated as authoritative for switch or policy existence.

## Build

Project build:

```powershell
dotnet build .\chrome-settings-net\ChromeSettingsNet\ChromeSettingsNet.csproj
```

Repo rebuild script:

```powershell
.\rebuild.cmd
```

That rebuilds the app in `Release` and places the output in:

`C:\bin\toolz\ChromeSettingsNet`

## Publish

Single-file, self-contained publish:

```powershell
dotnet publish .\chrome-settings-net\ChromeSettingsNet\ChromeSettingsNet.csproj -c Release -r win-x64 -p:PublishSingleFile=true -p:SelfContained=true
```

Output:

`chrome-settings-net\ChromeSettingsNet\bin\Release\net10.0-windows\win-x64\publish\ChromeSettingsNet.exe`

## Example Conservative Command Line

A current moderate example, based on verified switches in the official Chromium source tree used by this repo, is:

```cmd
SETX G_CHROME_CMDLINE_OPT "--disable-background-networking --disable-domain-reliability --metrics-recording-only --no-first-run --no-pings --no-service-autorun --disable-component-extensions-with-background-pages --disable-default-apps --no-default-browser-check --disable-default-browser-promo --disable-speech-api"

chrome.exe %G_CHROME_CMDLINE_OPT% --profile-directory="%G_CHROME_YOUR_PROFILE%"
```

If you want stronger settings, use the built-in privacy levels in the app instead of copying random command lines from blogs or flag dumps.

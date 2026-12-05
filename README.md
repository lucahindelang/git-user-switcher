<p align="center">
  <img src="assets/app.png" width="96" alt="Git User Switcher icon">
</p>

<h1 align="center">Git User Switcher</h1>

<p align="center">
  Switch between Git identities on Windows with one click – for GitHub, GitLab, Bitbucket,
  Azure DevOps, Codeberg or any self-hosted Git server.
</p>

<p align="center">
  <img src="docs/screenshot.png" width="720" alt="Git User Switcher – main window">
</p>

## Features

- **One-click switching** between profiles. Each profile sets the commit author (`user.name`, `user.email`) and the account Git uses to sign in to a host.
- **Works with any Git host**: quick picks for GitHub, GitLab, Bitbucket, Azure DevOps and Codeberg, or enter your own server. Pasted URLs are trimmed to the host automatically.
- **See who is active**: the current identity is shown at the top, and the matching profile is highlighted.
- **Sign in and store logins** through Git's own credential helper (Git Credential Manager). Each card shows whether a login is already stored.
- **Add, edit and delete profiles.** When you delete a profile, you can also remove its stored login.
- **English and German UI**, switchable in the title bar.
- **Tiny and portable**: a single `.exe` of ~200 KB, with no installer and no runtime to install.

## Download

Grab `GitUserSwitcher.exe` from the [latest release](../../releases/latest) and double-click it.

> **Windows SmartScreen:** the executable is not code-signed, so on first launch Windows may show
> "Windows protected your PC". Click **More info → Run anyway**. Every release is built from this
> repository's source by GitHub Actions. You can also build it yourself (see below).

**Requirements:** Windows 10/11 and [Git for Windows](https://git-scm.com/download/win), which includes Git Credential Manager.

## How it works

Activating a profile runs the equivalent of:

```sh
git config --global user.name  "<name>"
git config --global user.email "<email>"
git config --global credential.https://<host>.username "<username>"
```

The last line tells the credential helper which of your stored accounts to use for that host.

- **Sign in** (key icon) calls `git credential fill`, which opens the credential helper's sign-in window or browser flow, and stores the result with `git credential approve`.
- **Login check**: the app asks the credential helper non-interactively whether a login is stored. It never prompts and never displays your token.
- **Profiles** are stored in `%APPDATA%\GitUserSwitcher\profiles.json`, next to `settings.json` for the language.

<p align="center">
  <img src="docs/screenshot-add.png" width="560" alt="Add user dialog">
</p>

## Good to know

- A repository with its own `user.name` / `user.email` in `.git/config` overrides the global values.
- The sign-in part applies to HTTPS remotes. For SSH remotes (`git@host:…`) the SSH key decides the account. Only the commit author changes.
- Azure DevOps stores logins per organization (`useHttpPath`), so the login check may show "no login" even though one exists.

## Build from source

No SDK needed. The build uses the C# compiler that ships with Windows (.NET Framework 4.x):

```bat
build.cmd
```

The build writes `GitUserSwitcher.exe` to the repository root.

| Path | Purpose |
| --- | --- |
| `src/GitUserSwitcher.cs` | App logic (WPF, without the XAML compiler) |
| `src/MainWindow.xaml` | UI, embedded and loaded at runtime |
| `src/Strings.cs` | German and English UI strings |
| `tools/IconGen.cs` | Generates `assets/app.ico` during the build |

Tip: set the environment variable `GUS_DATA_DIR` to a temporary folder to try the app without touching your real profiles.

## Releases

Pushing a tag like `v1.0.0` triggers the GitHub Action. It builds the executable and publishes it as a release.

## License

[MIT](LICENSE)

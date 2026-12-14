# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by
[SignPath Foundation](https://signpath.org/).

## What is signed
Only the Windows release files of this repository: `Day8Launcher-win-x64.exe` (the launcher)
and `day8-launcher-win-x64.exe` (the command-line version). They are built by the GitHub Actions
workflow [`.github/workflows/build.yml`](.github/workflows/build.yml) from the tagged source in
this repository, and signed through SignPath after a maintainer approves the release. Nothing
built on a personal computer is ever signed.

## Team roles
- **Committers and reviewers:** members of the [RuisSoftware](https://github.com/RuisSoftware)
  organization with write access to this repository (Steel Hull Studio).
- **Approvers:** the owners of the RuisSoftware organization. Every signing request is approved
  by hand.

All team members use multi-factor authentication for GitHub and SignPath.

## Privacy
This program does not send any information to other networked systems unless the user asks
for it, except for what is needed for its job, listed here:
- **Day8 server list and updates** (`day8.steelhullstudio.nl`): the launcher downloads the list
  of Day8 servers and checks for a newer launcher and Day8Core version. These requests send no
  personal data; like any web request they reveal your IP address to the web server.
- **Game servers you see or choose:** the launcher pings listed servers (Steam A2S query) to show
  players and ping, and downloads the files of the server you join from that server.
- **Steam:** the launcher reads your local Steam installation to find 7 Days to Die. It does not
  send your Steam account data anywhere; the game itself signs in to Steam as usual.

There is no telemetry, no analytics and no advertising.

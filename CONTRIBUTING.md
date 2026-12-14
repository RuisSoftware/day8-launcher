# Working on Day8

## Branches
- **`development`**: where all work lands. Development builds come from here. Servers that set `day8_channel development` in `day8.cfg` get them.
- **`stable`**: only tested releases. Everyone gets these by default.
  - A release is a merge from `development` into `stable`, plus a version tag (`vX.Y.Z`).
  - Fixes for stable are made on `development` first and then merged.

## Issues
Bugs and ideas go in this repository's issue tracker. Pick a form, then label the issue:
- **Area:** `area: core`, `area: launcher`, `area: lua-api`, `area: content`, `area: nui`, ...
- **Type:** `type: bug`, `type: feature`, `type: task`
- **Priority:** `priority: high`, `medium` or `low`

Questions and help: the [Day8 forum](https://day8.steelhullstudio.nl/forum/).

## Commits
- Small commits with a clear message: what changed and why.
- Refer to issues with `#123`. Write `Fixes #123` to close one when the commit lands.

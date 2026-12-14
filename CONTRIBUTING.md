# Working on Day8

## Branches
| Branch | What it holds | Update channel |
|---|---|---|
| **`main`** | All work lands here, in small commits. | **development**: servers with `day8_channel development` and players who chose "Development updates" |
| **`stable`** | Only tested releases, each tagged `vX.Y.Z`. | **stable**: everyone, by default |

The channel names say what a server owner gets. `development` is clearer to them than `main`.

## Roadmap and issues
- **Issues are the backlog.** Every bug, idea and task is an issue with three labels:
  - an area: `area: core`, `area: launcher`, `area: lua-api`, `area: content`, `area: nui`, ...
  - a type: `type: bug`, `type: feature`, `type: task`
  - a priority: `priority: high`, `medium` or `low`
  - Waiting on something else: `status: blocked`.
- **A milestone is a release**, for example *Day8Core 0.7*. Every issue that should be in it gets that milestone. The milestones together are the roadmap (see `docs/ROADMAP.md` in day8-core).
- **Commits refer to their issue:** `Fixes #12` closes it when the commit reaches `main` on GitHub.
- Questions and help go to the [Day8 forum](https://day8.steelhullstudio.nl/forum/), not the issue tracker.

## Releasing
1. All issues in the milestone are closed, or moved to the next milestone.
2. Tests pass, and the build runs on the dev servers through the development channel.
3. Move `stable` to the tested commit of `main` (fast-forward) and tag it `vX.Y.Z`.
4. Publish to the stable channel:
   - Day8Core: `scripts/publish_mod.sh promote X.Y.Z`
   - launcher: `scripts/publish_site.sh stable`
5. Close the milestone.

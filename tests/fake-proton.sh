#!/bin/sh
# Stand-in for Proton in launcher tests: records how it was started and stays alive for a while.
echo "fake-proton args: $*" 
echo "fake-proton env: SteamAppId=$SteamAppId SteamGameId=$SteamGameId compat=$STEAM_COMPAT_DATA_PATH pwd=$(pwd)"
exec sleep "${FAKE_PROTON_SECONDS:-40}"

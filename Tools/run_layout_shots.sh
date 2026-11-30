#!/bin/bash
# 用 5 种窗口比例各跑一遍界面布局截图。输出到 docs/evidence/party_layout/。
cd "$(dirname "$0")/.."
E="$(pwd -W)/docs/evidence"
mkdir -p "$E"
for size in "1600 900" "1440 900" "1200 900" "1890 810" "960 960"; do
  set -- $size
  Builds/Windows_dev/PartyIslandTE.exe -screen-width $1 -screen-height $2 -screen-fullscreen 0 --fast-rounds --shots-layout "$E/party_layout" --quit-after 150 -logFile "$E/party_layout_$1x$2.log" > /dev/null 2>&1
  echo "$1x$2 done: $(grep -c '\[截图\]' "$E/party_layout_$1x$2.log") shots, exceptions $(grep -c Exception "$E/party_layout_$1x$2.log")"
done
echo ALLDONE

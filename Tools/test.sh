#!/bin/bash
# Unity なしのテストをまとめて動かし、失敗だけを見せる。  bash Tools/test.sh [絞り込み]
cd "$(dirname "$0")/.." && DOTNET_CLI_UI_LANGUAGE=en dotnet test Tools/CoreTests -c Release --nologo -v q ${1:+--filter "$1"} --logger "console;verbosity=${V:-normal}" 2>&1 | grep -vE "warning|^\s*$|NUnit Adapter|Discover|^  Passed|InvokeStub"

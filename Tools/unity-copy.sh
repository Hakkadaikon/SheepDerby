#!/bin/bash
# 作業コピーで Unity を動かす（本体のプロジェクトを開いたままでも、別々の確認を同時に行える）。
#   bash Tools/unity-copy.sh <コピー先フォルダ> <実行するメソッド> [-graphics]
src=$(cd "$(dirname "$0")/.." && pwd); dst=$1; method=$2
mkdir -p "$dst/Logs"
for d in Assets Packages ProjectSettings ModelSource Licenses; do
  robocopy "$(cygpath -w "$src/$d")" "$(cygpath -w "$dst/$d")" //MIR //NFL //NDL //NJH //NJS //NP //R:2 //W:1 > /dev/null
done
cp "$src/THIRD-PARTY-NOTICES.txt" "$dst/" 2>/dev/null || true
ver=$(sed -n 's/^m_EditorVersion: //p' "$src/ProjectSettings/ProjectVersion.txt" | tr -d '\r')
"/c/Program Files/Unity/Hub/Editor/$ver/Editor/Unity.exe" -batchmode -quit -projectPath "$(cygpath -w "$dst")" -logFile "$(cygpath -w "$dst/Logs/unity.log")" -executeMethod "$method"
code=$?
grep -E "error CS|Exception:|\[HCB\]|No valid Unity|Shader error" "$dst/Logs/unity.log" | sort -u | head -40
echo "exit=$code"; exit $code

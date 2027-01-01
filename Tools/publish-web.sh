#!/bin/bash
# Build/SheepDerby-Web を GitHub Pages（gh-pages ブランチ）に公開する。  bash Tools/publish-web.sh
# 音の素材を git に置けず GitHub 上ではビルドできないので、手元で作ったものを送る。
# 毎回1つのコミットだけのブランチに置き換え、リポジトリが太らないようにする。
set -e
cd "$(dirname "$0")/.."
site="$PWD/Build/SheepDerby-Web"
[ -f "$site/index.html" ] || { echo "先に -Step build-web を実行してください"; exit 1; }
touch "$site/.nojekyll"
export GIT_INDEX_FILE="$(git rev-parse --absolute-git-dir)/web-index"
rm -f "$GIT_INDEX_FILE"
git --work-tree="$site" -c core.autocrlf=false add -A -f .
commit=$(git commit-tree "$(git write-tree)" -m "ブラウザ版 $(git rev-parse --short HEAD)")
rm -f "$GIT_INDEX_FILE"
git push --force origin "$commit:refs/heads/gh-pages"

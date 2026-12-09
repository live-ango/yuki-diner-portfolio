#!/usr/bin/env bash
# 用法（不要在脚本里写死 Token）：
#   GITHUB_USER=你的用户名 GITHUB_TOKEN=你的Token REPO_NAME=yuki-diner-portfolio bash publish.sh
set -euo pipefail

: "${GITHUB_USER:?请设置 GITHUB_USER}"
: "${GITHUB_TOKEN:?请设置 GITHUB_TOKEN}"
REPO_NAME="${REPO_NAME:-yuki-diner-portfolio}"

echo "==> 创建仓库 ${GITHUB_USER}/${REPO_NAME}"
curl -sS -X POST "https://api.github.com/user/repos" \
  -H "Authorization: Bearer ${GITHUB_TOKEN}" \
  -H "Accept: application/vnd.github+json" \
  -d "{\"name\":\"${REPO_NAME}\",\"description\":\"结城食堂 · 游戏策划作品集\",\"homepage\":\"https://${GITHUB_USER}.github.io/${REPO_NAME}/\",\"private\":false}"

echo "==> 初始化本地仓库并推送"
git init -q
git add .
git -c user.name="${GITHUB_USER}" -c user.email="${GITHUB_USER}@users.noreply.github.com" commit -q -m "Add game design portfolio"
git branch -M main
git remote remove origin 2>/dev/null || true
git remote add origin "https://${GITHUB_USER}:${GITHUB_TOKEN}@github.com/${GITHUB_USER}/${REPO_NAME}.git"
git push -q -u origin main
git remote set-url origin "https://github.com/${GITHUB_USER}/${REPO_NAME}.git"

echo "==> 开启 GitHub Pages"
curl -sS -X POST "https://api.github.com/repos/${GITHUB_USER}/${REPO_NAME}/pages" \
  -H "Authorization: Bearer ${GITHUB_TOKEN}" \
  -H "Accept: application/vnd.github+json" \
  -d '{"source":{"branch":"main","path":"/"}}' || true

echo "==> 完成"
echo "在线地址：https://${GITHUB_USER}.github.io/${REPO_NAME}/"

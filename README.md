# 结城食堂 · 游戏策划作品集

面向游戏策划岗位投递的静态在线作品集，可直接托管在 GitHub Pages。

## 目录结构

- `index.html` — 作品集主页
- `styles.css` / `script.js` — 样式与轻量交互
- `assets/` — 角色立绘、菜品图标、报告图表（已压缩）
- `webgl/` — Unity WebGL 网页版构建产物，可在浏览器直接试玩（已开启解压回退，兼容 GitHub Pages）
- `docs/` — 邱敏简历 PDF、原始策划案 DOCX 与机制拆解报告 PDF
- `unity-project/` — 精简后的 Unity 工程源码（Scripts / Scenes / Prefabs / Art / Resources / Editor / ProjectSettings / Packages），已剔除 Library、字体大文件与备份文件

## 发布到 GitHub Pages

方式一：网页界面

1. 新建公开仓库，例如 `yuki-diner-portfolio`。
2. 把本目录全部内容上传到仓库根目录。
3. 进入 `Settings → Pages`，Source 选择 `Deploy from a branch`，分支选 `main`、目录选 `/ (root)`，保存。
4. 打开返回的 `https://<用户名>.github.io/<仓库名>/` 链接确认。

方式二：命令行

```bash
cd yuki-diner-portfolio
git init
git add .
git commit -m "Add game design portfolio"
git branch -M main
git remote add origin https://github.com/<你的用户名>/<仓库名>.git
git push -u origin main
```

随后在仓库 Settings → Pages 中启用 Pages。

## 投递前需要替换的占位内容

`index.html` 的 `#about` 区域包含姓名、邮箱、电话 / 微信、简历 PDF 的占位文字，请替换为真实信息。「完整工程仓库」按钮已指向本仓库的 `unity-project/` 目录。

## 内容来源

- 《结城食堂_完整游戏策划案.docx》v1.2（2026-11-06）
- 《空想花庭机制拆解报告.pdf》
- `D:\UnityProjects\DinerGame` Unity 工程

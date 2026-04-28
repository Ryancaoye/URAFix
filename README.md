# URAFix — Unity Animation Path Repair Expert

<p align="center">
  <img src="Editor/Icons/LOGO.png" alt="URAFix Logo" width="64"/>
</p>

<p align="center">
  <strong>自动检测并修复 Prefab 中 AnimationClip 的失效路径绑定</strong><br/>
  <em>Automatically detect and fix broken AnimationClip path bindings in Prefabs</em>
</p>

<p align="center">
  <a href="#安装方法">安装</a> •
  <a href="#核心功能">功能</a> •
  <a href="#使用流程">使用</a> •
  <a href="#更新记录">更新</a> •
  <a href="CHANGELOG.md">完整日志</a>
</p>

---

## 问题场景

当 Prefab 中的节点被 **改名**、**移动层级** 或 **删除** 时，AnimationClip 的路径绑定会失效（Animation 窗口黄色警告）。手动逐条修复费时易错，URAFix 让这个过程自动化。

## 核心功能

- 🔍 **全局扫描** — 一键扫描 Prefab 下所有 Animator/Animation 的 AnimationClip 失效 binding
- 🧠 **三级智能匹配** — SVN fileID 对比 → SVN .anim diff → Prefab 同名匹配
- ⚡ **一键批量修复** — APPLY 一键修复，支持 Undo (Ctrl+Z)
- ♻️ **被删除节点恢复** — 从 SVN 旧版本还原节点（含组件 + 属性 + 兄弟顺序）
- 🧩 **组件缺失检测** — 节点存在但绑定的组件已被删除（如 CanvasGroup）
- 🗑️ **分组删除动画** — 弃用动画一键清除
- 🌐 **中英双语** — 支持中文/English 界面切换
- 🎨 **Banana Dark 主题** — 精心设计的深色 UI

## 系统要求

- Unity **2022.3 LTS** 及以上版本
- 版本控制：**SVN**（需安装 `svn.exe` 命令行工具）
- Editor Only（不影响运行时性能）

## 安装方法

### 方法 A：通过 Package Manager 安装（推荐）

1. 打开 Unity 编辑器
2. 点击菜单栏：**Window → Package Manager**
3. 点击左上角 **+** 按钮
4. 选择 **Add package from git URL...**
5. 粘贴地址：
   ```
   https://github.com/Ryancaoye/URAFix.git
   ```
6. 点击 **Add**，等待下载导入
7. 通过 **Tools → UIFX → URAFix** 打开

> 💡 安装指定版本：`https://github.com/Ryancaoye/URAFix.git#v1.0.0`

### 方法 B：线下安装包

1. 从同事处获取 `URAFix.unitypackage`
2. 双击导入到项目中
3. 通过 **Tools → UIFX → URAFix** 打开

### 前置条件

安装前请确保 TortoiseSVN 已安装并勾选了 **command line client tools**，否则 SVN 相关功能不可用。

## 更新方法

### 方法 A：通过 Package Manager 更新（推荐）

1. 打开 **Window → Package Manager**
2. 在左侧列表中找到 **URAFix**
3. 如果有新版本，点击 **Update** 按钮

### 方法 B：强制更新到最新版本

1. 关闭 Unity
2. 删除项目 `Library/PackageCache/` 中 URAFix 相关缓存
3. 重新打开 Unity，UPM 自动拉取最新版本

## 使用流程

### 基本工作流

1. 在 **Prefab Mode** 中打开 Prefab，或在 Hierarchy 中选中 Prefab 实例
2. 打开 URAFix 窗口（**Tools → UIFX → URAFix**）
3. 点击 **SCAN** 扫描（自动定位 Prefab 根节点）
4. 查看扫描结果，确认路径推断是否正确
5. 勾选需要修复的分组（或全选）
6. 点击 **APPLY** 一键修复

### 变化类型标签

| 标签 | 说明 |
|------|------|
| **[名称更新]** | 节点被改名 |
| **[层级变化]** | 节点移动到不同父节点下 |
| **[改名&层级]** | 同时改名 + 移动层级 |
| **[已删除]** | 节点被删除，可从 SVN 旧版本恢复 |
| **[组件缺失]** | 节点存在但绑定的组件已被移除 |
| **[无法溯源]** | 节点不存在且 SVN 无删除记录 |

### 已删除节点恢复

扫描结果中标红的「已删除」节点 → 点击 **[恢复]** → 预览窗口确认 → 恢复到 Prefab（支持 Undo）

### 组件缺失处理

点击 **[处理]** → 三个选项：删除无效动画 / 恢复组件 / 我再看看

## 常见问题

**Q: 扫描没有结果？**
- 确保在 Prefab Mode 中或选中了 Prefab 实例
- 确保 AnimationClip 中确实有失效路径（Animation 窗口黄色警告）

**Q: SVN 相关功能不可用？**
- 确保已安装 SVN 命令行工具（TortoiseSVN 安装时勾选 command line client tools）

**Q: APPLY 后路径没变？**
- v1.0.0 已修复此 bug（suggestedPath == oldPath 的假修复）

## 更新记录

查看完整更新记录：[CHANGELOG.md](CHANGELOG.md)

### v1.0.0（2026-04-28）
- 分组删除动画按钮 / 删除节点&动画 / 操作后自动重扫
- 修复假修复 bug / 高亮溢出 bug

### v0.9.1（2026-04-28）
- 异步分步扫描 / 扫描帧动画 / 修复完成弹窗 / 国际化

### v0.9.0（2026-04-27）
- 组件缺失检测与恢复

### v0.8.0（2026-04-23）
- 被删除节点恢复 / 无法溯源标记 / 层级段高亮 / UI 圆角升级 / Icon 系统

[查看全部版本 →](CHANGELOG.md)

## 联系方式

功能建议 & Bug 报告：**liuyiran02@corp.netease.com**

## License

[MIT](LICENSE)

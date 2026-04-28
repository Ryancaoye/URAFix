# URAFix 更新记录

> Unity Rig Animation Fixer — 动画路径修复工具
> 菜单入口：Tools/UIFX/URAFix

---

## v0.9.1 — 2026-04-28

### 新功能
- **扫描帧动画**：SCAN 按钮在扫描期间播放雪碧图帧动画（8×4=32帧, 40ms/帧 ≈ 25fps）
  - 雪碧图：`Icons/扫描中_雪碧.png`（512×256），通过 `GUI.DrawTextureWithTexCoords` UV 裁剪
  - 动画最少播放 1.5 秒，扫描结束后自动延续
- **修复完成弹窗**（Banana Dark 风格）：APPLY 修复完成后弹出 `URAFixApplyResultDialog`
  - 显示自动修复数量 + 分类列出需要手动处理的项（已删除 / 组件缺失 / 无法溯源）
  - 替代原生 `EditorUtility.DisplayDialog`

### 改进
- **异步分步扫描**：扫描从同步阻塞改为 `delayCall` 链式分步执行（6 步），动画可流畅播放
  - `ScanAnimRepaint`（update）仅驱动本窗口重绘，`AsyncScanTick`（delayCall）负责扫描逻辑
  - SVN 操作拆步执行，避免阻塞和窗口弹出
- **设置按钮缩小**：左下角齿轮从 24×24 缩到 18×18
- **APPLY 扫描期间禁用**：扫描动画播放期间 APPLY 按钮灰显不可点击
- **状态栏扫描进度**：显示 `扫描中... (3/16)` 实时进度

## v0.9.0 — 2026-04-27

### 新功能
- **被删除节点恢复**：扫描发现 `[已删除]` 节点后，分组 Header 显示「恢复」按钮
  - 点击弹出**预览弹窗**，展示：节点名、旧版路径、父节点、SVN 版本号、挂载组件列表、属性快照
  - 确认后从旧版 Prefab（`svn cat -r {rev}`）复制被删节点到当前 Prefab，挂到原来的父节点下
  - 支持 `Undo`（Ctrl+Z 回滚），支持 Prefab Mode
  - 恢复完成后提示"组件外部引用可能需要手动重新指定"
- **Binding 行显示属性类型** — 每行上方从重复显示节点路径改为显示属性类型标签
  - 如 `Scale.x`、`Rotation.y`、`Color.a`、`AnchorPos.x`、`Active`、`Image.Color.r`
  - 节点名已在分组 Header 显示，行内改为属性标签更有信息量

### 改进
- **目标对象可选**：不填目标对象时，底部「扫描所有动画路径」扫描 Hierarchy 当前选中对象；填了目标对象后右侧出现「单独扫描」按钮
- **去掉行内 ✕ 按钮**：移除每行右侧的清除建议按钮，减少视觉干扰；`…` 手动选择按钮仅在需要时显示
- **已删除节点分组 Header 变红**，与可修复节点（青色）视觉区分

## v0.7.0 — 2026-04-21

### 新功能
- **变化类型标签**：扫描结果每条 binding 显示变化原因标签
  - `[名称更新]` — 节点被改名（如 `img_Glow` → `img_Glow_name`）
  - `[层级变化]` — 节点移动到不同父级下（如 `img_Glow_3` → `cengji_test/img_Glow_3`）
  - `[改名&层级变化]` — 名字和层级同时改变
  - `[已删除]` — 节点已从 Prefab 中删除（红色显示，默认不选中，无法修复）
- **已删除节点检测**：通过 SVN Prefab fileID 对比检测新版 Prefab 中消失的节点，标记为 `[已删除]`

---

## v0.6.0 — 2026-04-21

### 新功能
- **SVN Prefab fileID 精确追踪**（`TrySvnPrefabDiff`）
  - 获取 `.anim` 文件的 `Last Changed Rev`，用该版本号通过 `svn cat -r {rev}` 拿到旧版 Prefab YAML
  - 解析新旧 Prefab 的 `fileID → 节点名 → 完整层级路径` 映射
  - 同一 fileID 路径不同 → 精确追踪改名 + 层级移动
  - 完美解决"节点改名后动画路径失效"的场景（之前仅靠 SVN .anim diff 无法检测）
- **Prefab 同名匹配兜底**（`TryPrefabPathMatch`）
  - 无需 SVN，在当前 Prefab 所有子节点路径中按末段名精确查找
  - 处理层级移动但未改名的简单场景
- **三级匹配优先链**：
  1. SVN Prefab fileID 对比（改名 + 移动 + 删除）
  2. SVN .anim diff（.anim 文件自身路径变化）
  3. Prefab 同名匹配（兜底）

### Bug 修复
- **Scene 实例无法获取 Prefab 路径**：`AssetDatabase.GetAssetPath` 对 Scene 中的 Prefab 实例返回空
  - 增加三层兜底：`PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot` → `PrefabUtility.GetCorrespondingObjectFromSource` → `AssetDatabase.FindAssets` 按名搜索
- **C_Cyan 颜色未定义**：分组 UI 添加后遗漏 `C_Cyan` 颜色常量定义，导致编译失败进入 Safe Mode → 已加回
- **模糊匹配乱配**：SVN 不可用时所有 binding 错误匹配到唯一新路径 → 屏蔽模糊匹配，改用精准方案
- **URAFixDebug.cs 残留**：调试脚本未删除导致编译冲突 → 已删除

### 改进
- **屏蔽模糊匹配**：`FuzzyMatchFallback` / `FuzzyMatchSingle` 代码保留但不调用，避免误匹配
- **安装 SVN CLI**：引导用户在 TortoiseSVN 安装中启用 `command line client tools`

---

## v0.5.0 — 2026-04-21

### 新功能
- **节点分组折叠**：Clip 内的 binding 列表按 `oldPath`（节点名）分组，每组有独立折叠 Header
  - 分组 Header 显示：节点名（青色）+ 已选/总条数 + 「全选」切换按钮（点一次全选，再点取消）
  - 分组内每行只显示属性名（如 `m_LocalRotation.x`）+ 新路径，不再重复节点路径
  - 行高从 44px 压缩为 28px，大幅减少滚动量

### 说明（非 Bug）
- **只选部分 binding，但同节点其他属性也被修复**：这是正确行为。`SerializedObject` 修复按 `oldPath→newPath` 映射批量操作，同节点的所有曲线（position/rotation/scale/color…）共享同一个 path 字段，必须一起改，否则只改一半会导致动画错误



> Unity Rig Animation Fixer — 动画路径修复工具
> 菜单入口：Tools/UIFX/URAFix

---

## v0.4.0 — 2026-04-21

### Bug 修复
- **应用修复后 count=0 / 无法写入问题**
  - 根因1：`Undo.RecordObject` 放在 `ApplyModifiedProperties` 之后，顺序错误导致 Unity 忽略修改，改为在修改前调用
  - 根因2：`ApplyModifiedPropertiesWithoutUndo` 配合 `Undo.RecordObject` 使用方式错误，改为 `ApplyModifiedProperties`
  - 根因3：Unity 2022 中 AnimationClip 序列化 float 属性实际存储在 `m_EditorCurves` 而非 `m_FloatCurves`，Euler 旋转存储在 `m_EulerEditorCurves` 而非 `m_EulerCurves`，补充这两个数组名
- **Debug 命名空间冲突**：`using System.Diagnostics` 与 `UnityEngine.Debug` 冲突，改为显式 `UnityEngine.Debug.Log`

---

## v0.3.0 — 2026-04-21

### 新功能
- **全选 / 全不选**：底部操作栏新增「全选」「全不选」按钮，以及「已选 N/M 条」计数显示
- **扫描后默认全不选**：扫描完成后所有 binding 默认未选中，需用户主动选择后再应用修复，防止误操作

### Bug 修复
- **Rotation 关键帧被烘焙问题（重要）**：修复应用修复后 Rotation 轨道变成密集逐帧烘焙关键帧的问题
  - 根因：原来用 `AnimationUtility.GetEditorCurve / SetEditorCurve` 搬运 binding，Unity 内部会将 Quaternion Rotation 曲线展开烘焙
  - 修法：改用 `SerializedObject` 直接修改 `.anim` 序列化文件中的 `path` 字段，不碰曲线数据本身
  - 覆盖所有曲线类型：`m_RotationCurves` / `m_CompressedRotationCurves` / `m_EulerCurves` / `m_PositionCurves` / `m_ScaleCurves` / `m_EditorCurves` / `m_EulerEditorCurves` / `m_PPtrCurves`

---

## v0.2.0 — 2026-04-21

### 性能优化（卡顿修复）
- **根治卡顿元凶**：`DrawSvnSettingsPanel()` 在每次 `OnGUI` 中调用 `ResolveSvnExe()`，后者会同步启动 `where.exe` 子进程并 `WaitForExit()`，导致窗口拖动 / 鼠标悬停时每帧阻塞 ~100-500ms
  - 修法：新增 `_svnExeResolved` 缓存字段，`RefreshSvnCache()` 只在 `OnEnable` 和手动点「保存/重置」时执行一次
- **消灭 `EditorGUI.DrawRect`**：所有背景绘制从 `GL` 立即模式改为 1×1 纹理 + `GUIStyle.normal.background`，零运行时 GPU draw call 开销
- **消灭 `OnGUI` 内临时 `new GUIStyle`**：预缓存 `_stylePathOrange` / `_stylePathRed` / `_styleClipBadge`，消除每帧 GC 分配
- **`wantsMouseMove = false`**：禁止持续监听鼠标移动事件，防止 hover 触发 repaint 风暴
- **去掉 `_styleCardHeader` 的 hover 颜色**：有 hover 状态的 GUIStyle 会让 Unity 持续监听鼠标并频繁 Repaint

---

## v0.1.0 — 2026-04-20

### 初版功能
- **Banana UI 风格界面**：深色主题，顶部标题栏 + 四格彩色统计（无效绑定 / 可自动修复 / 需手动处理 / 无法匹配）
- **Clip 折叠卡片**：按 AnimationClip 分组，点击 Header 折叠/展开
- **Binding 行**：复选框 + 旧路径（灰）+ 箭头 + 新路径（绿/橙/红）+ 右侧操作按钮
  - `✕` 清除自动建议
  - `…` 弹出候选路径 GenericMenu
- **SVN diff 精准推断**：`svn cat -r BASE` 拿旧版 `.anim`，解析 path 列表，推断改名/移动映射
- **Levenshtein 模糊匹配兜底**：SVN 不可用时自动切换，编辑距离 ≤ 2 且唯一最优时自动建议
- **SVN 路径配置**：折叠面板支持手动指定 `svn.exe` 路径并持久化到 EditorPrefs
- **Undo 支持**：应用修复操作可 Ctrl+Z 回滚
- **全局扫描**：一键扫描 Prefab 下所有 Animator / Animation 组件的全部 AnimationClip

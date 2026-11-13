# AR ChemLab — Stage 2 元素界面 + 表面扫描改进

本次只实现 H/O 元素选择、信息显示和新版表面扫描提示。原子生成、实验台放置与锚定、拖动、分子和化学反应尚未实现。

## 在 iPhone 上看新版

1. 用数据线连接并解锁 iPhone。
2. 打开已有工程 `/Users/jiachen/Final_Project/Builds/Stage1-iOS/Unity-iPhone.xcodeproj`。目录名保留 Stage1-iOS，是为了继续使用原工程；里面已更新为 Stage 2 场景。
3. 若 Xcode 提示工程已在外部更新，重新载入磁盘上的版本。
4. 顶部选你的 iPhone，点击 Run（Command + R）。沿用个人 Team 与 Bundle Identifier。
5. 安装后应看到 AR CHEMLAB 标题、实验说明、中间准星、底部 H/O 元素卡片。

如果仍显示旧版 “Surface Test” 文字，先确认打开的是上述路径的工程，并重新点击 Run。手机上已安装的 App 不会因为 Unity 中修改了文件就自动更新。

## 摄像头判断修复

用户已授权摄像头但界面仍显示 CAMERA ACCESS。已移除会提前阻断扫描的通用 Application.HasUserAuthorization(WebCam) 检查，改用 ARCameraManager.permissionGranted，并结合近期 frameReceived 事件判断。未创建 AR 摄像头子系统时显示 STARTING AR，而非误报拒绝权限；跟踪未就绪时显示 ARSession 状态和原因。此改动不修改 iOS 摄像头权限，也不再次请求扩大权限。手机端结果仍需重新安装验证。

## 扫描方式与本次修复

旧场景用 AR Default Plane Prefab 画出了所有检测面。ARKit 在扫描过程中会扩大、重估和合并边界，视觉上就会出现很多块、边界变化。此现象不等于它已准确识别整张桌子。

新版不渲染原始多边形。ARPlaneManager 仍持续检测水平面；ARRaycastManager 从屏幕准星位置只查询 `PlaneWithinPolygon` 命中点，不使用无限延伸的平面。

候选点必须满足：

- 平面朝上、正在 Tracking，且没有被另一个平面合并。
- 已取消未经真机验证的最小 0.30 m 尺寸和 0.25–2.00 m 距离限制。
- 有效命中立即显示黄色圆环；同一平面上的准星命中点连续 0.65 秒保持在起始点 3.5 cm 范围内后变绿。

有效命中先显示 `SURFACE FOUND` 和黄色圆环，稳定后显示 `SURFACE READY` 并变为薄荷绿。圆环直径约 13 cm、线宽约 6 mm。圆环只表示准星命中点，不表示桌面完整边界。小幅显示位置变化用平滑插值处理；它不是已固定的 AR 锚点。移动到另一平面、累计漂移超限时只重置绿色就绪计时，不隐藏有效命中的黄色圆环；丢失命中或跟踪时隐藏。

请将准星指向想使用的桌面，轻微改变视角帮助扫描，然后停稳约一秒。它目前识别的是水平面，不能自动区分桌子和地板。此轮真机体验仍需要验收，不能仅凭编辑器测试断言物理跟踪已稳定。

## 界面功能

- H：Hydrogen，原子序数 1，相对原子质量约 1.008。
- O：Oxygen，原子序数 8，相对原子质量约 15.999。
- 点击卡片会切换选中边框、符号、名称、信息与按钮颜色。
- “Add … atom” 本阶段只给出尚不可生成的提示，不会创建原子。下一阶段读取 `ElementSelectionUI.SelectedElement` 作为生成所选原子的依据。
- 顶部实验式只是第一版教学目标；反应按钮与反应过程尚未实现。
- 当前 UI 使用英文，默认 TMP 字体不包含中文；中文说明保存在此文件中。

## Unity Editor 中的位置

打开 `Assets/ARChemLab/Scenes/Stage2_ChemLab.unity`。旧的 Stage1_SurfaceDetection 场景保留供对照，不再作为默认构建场景。

```text
AR Session
XR Origin
  Camera Offset
    Main Camera
Focused surface indicator（运行时按有效命中显示）
ChemLab UI
  Safe Area
    Header
    Experiment brief
    Surface Target
    Scan guidance
    Element tray
EventSystem
```

- **XR Origin / AR Plane Manager**：Detection Mode = Horizontal；Plane Prefab 留空，使原始检测面保持不可见。不要重新赋回旧的 DetectedHorizontalPlane Prefab。
- **XR Origin / AR Raycast Manager**：提供 AR 平面多边形射线查询，无需 Raycast Prefab。
- **ChemLab UI / Canvas**：Screen Space Overlay；Canvas Scaler = Scale With Screen Size，1080×1920，Match Width = 0；有 Graphic Raycaster。
- **ChemLab UI / Element Selection UI**：Hydrogen、Oxygen 指向 `Assets/ARChemLab/Elements` 内的两个 ScriptableObject；其余引用已指向对应卡片边框、符号、名称、事实、说明、按钮与反馈文字。
- **ChemLab UI / Lab Surface Scanner**：Plane Manager、Raycast Manager 指向 XR Origin；Aim Point 指向 Surface Target；Surface Marker 指向 Focused surface indicator；Status、Guidance 与 Safe Area 指向同名 UI 对象。
- **H/O 卡片**：Button 的 On Click 分别调用 `SelectHydrogen()` / `SelectOxygen()`；Add 按钮调用 `RequestAtom()`。
- **EventSystem**：使用 InputSystemUIInputModule 和官方默认 UI 输入 Actions，支持触摸和鼠标。
- **RoundedPanel / Disc**：程序生成的免费 UI 图片，Import Mode = Single，面板使用 Sliced 九宫格圆角，无第三方美术依赖。

## 完整脚本

| 文件 | 职责 |
| --- | --- |
| `Scripts/ElementDefinition.cs` | 元素数据资产类型 |
| `Scripts/ElementSelectionUI.cs` | 选中元素、同步信息与按钮反馈 |
| `Scripts/LabSurfaceScanner.cs` | 准星射线查询、候选平面过滤、扫描提示、安全区域 |
| `Scripts/SurfaceTracking/SurfaceStabilityFilter.cs` | 平面切换、漂移与持续时间判断 |
| `Editor/Stage2Setup.cs` | 生成场景、修正 UI 图片、更新现有 iOS 工程 |
| `Editor/RunSurfaceTests.cs` | 在编辑器运行扫描回归测试 |
| `Tests/Editor/SurfaceStabilityFilterTests.cs` | 五项稳定性行为测试 |

引用已经通过编辑器工具配置，不需要再逐个拖入。Create Lab Interface 在场景已存在时会停止，防止覆盖手动调整。

## 验证

已完成：脚本编译；五项 EditMode 测试（5 passed / 0 failed）；iPhone 11 竖屏比例布局检查；Play 模式 H→O 卡片点击及 Add 提示检查；Stage 2 Unity iOS 导出；Xcode 原生构建（BUILD SUCCEEDED，未签名、未安装）。

原生构建日志：`/private/tmp/archemlab-stage2-native-rebuild.log`。手机上的新版界面和扫描稳定性尚待用户安装验收。

测试可从 `AR ChemLab > Stage 2 > Run Surface Stability Tests` 重跑，或打开 `Window > General > Test Runner` 的 EditMode，选择 ARChemLab.SurfaceTracking.Tests。

真机检查：

1. 应只出现一个准星/有效命中圆环，不能再出现很多片原始检测网格。有效命中先出现黄色圆环。
2. 对准桌面停稳后出现 SURFACE READY；快速移动到另一个区域时重新等待。
3. 对准墙面或镜头离开可用水平面时不保留旧圆环。
4. 遮挡摄像头时撤回可用状态；恢复后重新扫描。
5. 点击 H/O 能切换详情，底部面板不被刘海与 Home 指示条遮挡。

## 常见问题

- **编辑器中央黑色**：没有配置 XR Simulation；编辑器只预览 UI，摄像头与扫描必须在 iPhone 验收。EDITOR PREVIEW 是正常状态。
- **黄色圆环不变绿**：准星仍在移动。停稳约一秒；先看有纹理的桌子，避开纯白、反光、透明表面。
- **一直 SCANNING**：查看提示中的水平面数量。没有水平面时继续从不同角度缓慢扫描；已有水平面却无命中时，把准星移向桌面中部。
- **仍有很多块平面**：确认运行的是 Stage2_ChemLab 场景，且 AR Plane Manager 的 Plane Prefab 为空；旧 App 需要重新安装更新。
- **UI 按钮不能点击**：确认 EventSystem、InputSystemUIInputModule、Canvas Graphic Raycaster 存在，卡片内的 Card fill 和 Add atom Image 的 Raycast Target 开启。
- **切换元素后文字变方框**：使用项目已导入的 LiberationSans SDF；不要直接把英文文案换成中文而不更换字体。
- **真机表面仍漂移**：本次主要修复显示杂乱和候选稳定判断，尚未实现实验台锚定。记录光照、桌面材质、移动方式，并提供手机录屏来判断是跟踪误差还是显示问题。

## 重新构建

先退出 Play 模式、等待编译，再执行 `AR ChemLab > Stage 2 > Update Existing iOS Project`。它以 Append 方式更新现有 Xcode 工程，并保留当前符号脚本的输入列表、去除 Append 产生的重复构建步骤引用。当前工程的 GameAssembly 脚本沙盒、UnityFramework 模块验证和符号脚本输入项曾做兼容性修复；若手动重新生成全新工程，需要重新核对这些配置，不能假设新工程会自动继承。

[AR Foundation 平面组件](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/features/plane-detection/arplane.html) · [平面射线查询](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/features/raycasts/single-raycasts.html)

## 摄像头与即时圆环补丁验证

本轮已移除当前扫描器中的通用 WebCam 授权阻断；增加 ARCameraManager 权限与近期相机帧判断。有效命中立即显示黄色圆环，稳定后变绿。5 项稳定性测试通过；iOS 原生构建 BUILD SUCCEEDED，日志 `/private/tmp/archemlab-camera-fix-build.log`。尚未签名安装或在用户手机上验证，需在现有 Xcode 工程点击 Run 更新。

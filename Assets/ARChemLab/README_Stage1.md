# AR ChemLab — Stage 1：iOS 水平面检测

> 后续真机反馈：原始检测面出现多块和边界跳动，Stage 1 尚未完成体验验收。请优先使用 README_Stage2.md 与 Stage2_ChemLab 场景；本文件保留为最初诊断版本的记录。

目标：在真实 iPhone 上看到摄像头画面，缓慢扫描桌面后显示半透明检测面，并看到跟踪状态和已跟踪表面数量。本阶段尚不放置实验台、不生成原子。

## 环境与包

- Unity 6000.3.25f1；iOS Build Support 已安装。
- AR Foundation `6.3.5`、Apple ARKit XR Plugin `6.3.5`。
- 项目现有 Input System `1.20.0`、URP `17.3.0`、uGUI `2.0.0`（含 TextMeshPro）。
- 已导入 TMP Essential Resources；诊断文字暂用英文，默认 LiberationSans 字体不覆盖中文。
- iOS 最低部署版本暂定 15.0；测试范围为 iPhone 11 及更新的 ARKit 支持机型。机型范围不会通过此部署版本自动限制。

## 已创建内容

- 场景：`Assets/ARChemLab/Scenes/Stage1_SurfaceDetection.unity`
- 平面 Prefab：`Assets/ARChemLab/Prefabs/DetectedHorizontalPlane.prefab`
- 运行脚本：`Assets/ARChemLab/Scripts/ARSurfaceStatus.cs`
- 编辑器配置工具：`Assets/ARChemLab/Editor/Stage1Setup.cs`
- iOS XR 配置：`Assets/ARChemLab/IOSXRSettings.asset`，以及 XR Management 创建的 ARKit Loader 资源。

原 SampleScene 保留；Stage 1 场景是构建列表唯一启用的场景。现有其他构建条目保留但禁用。

## 打开与检查 Unity Editor

1. 用 Unity Hub 打开 `/Users/jiachen/Final_Project`，选择 6000.3.25f1。
2. 等待右下角编译/导入指示结束。打开 `Window > General > Console`；检查新增脚本没有编译错误。
3. 双击 `Assets/ARChemLab/Scenes/Stage1_SurfaceDetection.unity`。
4. 进入 `Window > Package Manager`，在 In Project 中核对 AR Foundation 和 Apple ARKit XR Plugin 都是 6.3.5。
5. 打开 `Edit > Project Settings > XR Plug-in Management`，选择 iOS 标签，确认 ARKit 已勾选、Initialize XR on Startup 已启用。
6. 打开 XR Plug-in Management 下的 Project Validation，选择 iOS，检查未通过项并阅读原因；无需启用 Face Tracking。
7. 打开 `Edit > Project Settings > Player > iOS > Other Settings`，核对：
   - Bundle Identifier：`com.jiachen.archemlab`（开发用标识；签名冲突时可改为你自己的唯一标识）。
   - Camera Usage Description：已填写 AR ChemLab 检测真实表面的用途。
   - Target minimum iOS Version：15.0。
   - Scripting Backend：IL2CPP。
   - Graphics APIs：Metal，Auto Graphics API 关闭。
   - Active Input Handling：Input System Package (New)。
8. `Assets/Settings/Mobile_Renderer.asset` 与 `PC_Renderer.asset` 的 Renderer Features 中均应有 AR Camera Background。iOS 默认使用 Mobile 渲染质量；给两者添加背景功能可避免切换质量后摄像头黑屏。

## Hierarchy 和 Inspector 引用

```text
AR Session
XR Origin
  Camera Offset
    Main Camera
Surface Test UI
  Safe Area
    Status Panel
      Surface Status
```

- **AR Session**：AR Session + AR Input Manager，使用官方菜单生成的默认设置。
- **XR Origin**：XR Origin + AR Plane Manager。XR Origin 的 Camera 指向 Main Camera，Camera Floor Offset Object 指向 Camera Offset，Camera Y Offset = 0。AR Plane Manager 的 Detection Mode = Horizontal；Plane Prefab 指向 DetectedHorizontalPlane。
- **Main Camera**：Camera、Audio Listener、AR Camera Manager、AR Camera Background、Input System 的 Tracked Pose Driver。位置和旋转使用官方 Mobile AR 菜单生成的 HandheldARInputDevice/XRHMD 绑定；Near = 0.1，Far = 20，Tag = MainCamera。场景没有第二台摄像机。
- **Surface Test UI**：Canvas（Screen Space Overlay）、Canvas Scaler、AR Surface Status 脚本。Canvas Scaler = Scale With Screen Size，1080 × 1920，Match = 0.5。
- **AR Surface Status**：Plane Manager 指向 XR Origin；Status Text 指向 Surface Status 的 TextMeshProUGUI；Safe Area Panel 指向 Safe Area。脚本每帧统计仍在跟踪、未被合并的平面，并适配刘海安全区域。
- **DetectedHorizontalPlane Prefab**：AR Plane、AR Plane Mesh Visualizer、Mesh Filter、Mesh Renderer、Mesh Collider、Line Renderer，使用官方默认检测面材质和边界。无需把 Prefab 手动拖进场景；AR Plane Manager 检测后自动创建实例。

这些对象和引用已经通过配置工具生成，无需手动再次添加脚本。`Stage1Setup.cs` 只用于 Editor，不会进入手机运行逻辑。

## 真机运行

1. 使用数据线连接并解锁 iPhone，按手机提示信任电脑。在 iPhone 的“设置 > 隐私与安全性 > 开发者模式”按系统要求启用开发者模式。
2. Unity 菜单 `AR ChemLab > Stage 1 > Switch to iOS`，等待导入与编译结束。窗口标题应包含 iOS。
3. 选择 `AR ChemLab > Stage 1 > Build iOS Xcode Project`。此工具只导出当前 Stage 1 场景，输出到项目的 `Builds/Stage1-iOS`。若此目录已存在，工具会停止，防止覆盖；需要重新导出时，用 `File > Build Profiles > iOS > Build` 选择一个新的空文件夹。若 iOS 尚未激活，先选择 iOS 平台，再点击 Switch Platform。
4. 如果已存在成功导出的工程，可跳过上一步。打开输出目录的 `Unity-iPhone.xcodeproj`。
5. 在 Xcode 左侧选中 Unity-iPhone 项目，再选择 Unity-iPhone target。在 `Signing & Capabilities` 勾选 Automatically manage signing，并选择你自己的开发 Team。若没有账号，在 Xcode > Settings > Accounts 中自行添加 Apple ID。
6. Xcode 顶部 Scheme 选择 Unity-iPhone，运行设备选择连接的真实 iPhone，点击 Run。首次需要等待编译和签名；若手机提示不受信任，按系统提示在“设置 > 通用 > VPN与设备管理”信任开发者。
7. 首次打开 App 允许摄像头访问。在光线充足、有纹理的桌面前，从不同角度缓慢移动手机。

Unity Editor 的 Play 模式不会直接使用 iPhone 的 ARKit 摄像头；本阶段没有开启 XR Simulation。Mac 上黑背景或没有检测面不能替代真机验收。

## 验收清单

- 摄像头实时画面可见，顶部状态面板不被刘海遮挡。
- 初始提示扫描桌面；扫描后出现半透明检测面及边界。
- 状态出现 `SessionTracking`，Tracked planes 至少为 1。
- 移动手机时，检测面相对真实桌面保持稳定；不要求平面数量始终为 1，ARKit 会更新、合并检测面。
- 暂时遮挡摄像头或进入暗处时，提示跟踪状态；恢复光照和扫描后能继续跟踪。
- 关闭并重新进入 App 可重新扫描。

## 常见错误

| 现象 | 检查和处理 |
| --- | --- |
| 摄像头黑屏 | iPhone 设置中给 App 摄像头权限；确认 iOS ARKit Loader 已启用；确认 Main Camera 的 AR Camera Background 和当前 URP Renderer 的 AR Camera Background feature 都存在。 |
| 有画面但没有平面 | 使用有纹理的桌面，避免纯白、玻璃、镜面和暗处；缓慢换角度扫描；确认 AR Plane Manager 为 Horizontal、Plane Prefab 非空。 |
| 有平面计数却看不到面 | 检查平面 Prefab 的 Mesh Renderer、材质与 AR Plane Mesh Visualizer；使用已生成的 Prefab。 |
| `No active ... subsystem` / Unsupported | 确认真机运行、iOS ARKit 已启用；Mac Play 模式未配置 XR Simulation 时没有 iPhone AR 子系统。 |
| `Error building Player because scripts are compiling` | 等待 Unity 编译完成，再执行导出。切换 iOS 后尤其需要等待。 |
| 找不到 TMP 字体或 UI 文字 | `Window > TextMeshPro > Import TMP Essential Resources`；确认 Surface Status 的 Font Asset 指向 LiberationSans SDF。 |
| Xcode 提示签名或 Bundle ID 冲突 | 选择个人 Team；把 Bundle Identifier 改为自己的唯一值，并保持 Unity 和 Xcode 一致。 |
| 找不到 iPhone | 解锁、检查数据线、信任电脑、启用开发者模式，并在 Xcode 的 Devices and Simulators 中检查配对状态。 |
| xcodebuild 指向 CommandLineTools | 可在单次终端命令前设置 `DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer`；或在 Xcode Settings > Locations 中选择对应 Command Line Tools。 |

## 配置工具与 CLI

菜单工具可生成场景、切换平台、导出工程。Create Surface Detection Scene 在场景已存在时会停止，避免覆盖手动修改。

只有在关闭此项目的 Unity Editor 后，才可对同一路径使用第二个 Unity 批处理进程。例如已有场景的导出命令：

```sh
DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer \
/Applications/Unity/Hub/Editor/6000.3.25f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -quit -projectPath /Users/jiachen/Final_Project \
  -buildTarget iOS -executeMethod ARChemLab.Editor.Stage1Setup.BuildIOS \
  -logFile /private/tmp/archemlab-stage1-build.log
```

上述 CLI 与菜单共用构建代码，输出目录已存在时同样停止。Unity CLI 无法代替手机信任、Apple 签名和真实桌面检测。

## 本次验证记录（2026-11-11）

- 已在 Unity 6000.3.25f1 中生成并打开场景，切换到 iOS 后完成脚本编译。
- 静态检查通过：匹配的 AR 包版本、单一主摄像机、Horizontal 检测模式、非空 Prefab 和 Inspector 引用、ARKit Loader、XR 启动配置、两个 URP 背景功能及构建场景。
- 已成功导出 `Builds/Stage1-iOS/Unity-iPhone.xcodeproj`，包含 IL2CPP 输出和 ARKit 原生库。
- 已检查导出的 Info.plist：摄像头说明、arm64 / metal / arkit 能力及竖屏配置存在。
- 首次导出的 actool 路径问题已通过构建工具为当前 Editor 进程设置 DEVELOPER_DIR 修复，重新导出成功。
- 尚未执行 Xcode 原生编译、Apple 开发签名、手机安装或真实桌面检测。设备检查时配对 iPhone 的状态为 unavailable；需要连接并解锁手机后继续验收。
- Unity 导入和 iOS 构建可能自动序列化 URP 设置资源；未清理项目开始前已有的修改和删除项。

## 官方参考

- [AR Foundation 6.3 场景配置](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/project-setup/scene-setup.html)
- [URP 摄像头背景配置](https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/project-setup/universal-render-pipeline.html)
- [ARKit 项目配置](https://docs.unity3d.com/Packages/com.unity.xr.arkit@6.3/manual/project-configuration-arkit.html)

Stage 1 真机验收通过后再进入 Stage 2。后续第一版范围：H/O 元素、原子组合区与反应区、分子模型和气体示意同时显示、用户亲手配齐 2H₂ + O₂，再点火生成 2H₂O，提供缺少/多余反应物提示。

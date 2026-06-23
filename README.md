# Dethstanding Scan — URP

Unity URP 下的死亡搁浅扫描效果复刻与改进。基于 [FengLvv 的原版实现](https://zhuanlan.zhihu.com/p/697271173) 进行了性能优化和视觉增强。

## 效果展示

### 原版参考

<img width="600" height="337" alt="原版扫描效果1" src="https://github.com/user-attachments/assets/0c8935e3-c8c3-449b-ab9f-3feac8c83f7d" />
<img width="600" height="369" alt="原版扫描效果2" src="https://github.com/user-attachments/assets/123a4af8-f07f-4e71-8823-01f934d0bf32" />
<img width="300" height="168" alt="原版扫描效果3" src="https://github.com/user-attachments/assets/588fc4cf-a652-43ba-a4d6-14f437250728" />
<img width="289" height="174" alt="原版地面标记" src="https://github.com/user-attachments/assets/0cd3a446-bdb2-4b09-a39a-755b15cd91eb" />

### 我的实现

| | |
|---|---|
| ![扫描线噪声扰动](Images/效果图1.png) | ![森林扫描全景](Images/效果图2.png) |
| ![森林扫描全景2](Images/效果图3.png) | ![森林扫描另一角度](Images/效果图4.png) |
| ![地面标记俯视](Images/效果图5.png) | |

## 技术实现

### 扫描后处理（Scan.shader）

- 深度图重建世界坐标，`frac + smoothstep` 生成同心圆扫描线
- Sobel 描边：合并水平/垂直为单次函数，8 次采样（原版 16 次），`dot(sobel,sobel)` 替代 `sqrt`
- 噪声纹理扰动扫描线边缘，打破完美圆弧
- 三段式推进节奏：Rush（瞬冲）→ Stall（屏息）→ Advance（渐远），DOTween Sequence 驱动

### 地面标记（DrawMark.shader）

- `DrawMeshInstancedIndirect` 单 draw call 绘制全部标记
- Billboard 朝向相机 + 片段着色器写深度（SV_DEPTH）
- 顶点阶段计算 `dirToCam` 传给片段复用，`type == -1` 提前剔除

### C# 脚本（ScanFeatures.cs）

- `RaycastCommand.ScheduleBatch` 批量射线替代逐帧单发 `Physics.Raycast`
- 三个 `Queue<GameObject>` 对象池管理粒子生命周期
- `_marksDirty` 脏标记，仅数据变化时上传 `GraphicsBuffer`
- `MaterialPropertyBlock` 字段复用，避免每帧 `new`

## 相比原版的改动

| 类别 | 原版 | 改进后 |
|------|------|--------|
| 射线检测 | `Physics.Raycast` + `async UniTask.Yield()` 逐行 | `RaycastCommand.ScheduleBatch` 一次性批量 |
| 粒子管理 | `Instantiate` 每次新建 | 对象池复用 |
| GPU 上传 | 每帧 `SetData` | 脏标记，仅变化时上传 |
| Sobel 采样 | 两个函数共 16 次采样 + `sqrt` | 合并为 1 个函数 8 次采样 + `dot` |
| 扫描线边缘 | 完美圆弧 | 噪声纹理扰动 |
| 参数控制 | 硬编码 | `blackBandIntensity`、`depthMaskDecay`、`outlineTransitionWidth`、`centerFadeout` 等全部面板可调 |
| ConfigureInput | 请求 Color + Normal + Depth | 仅请求 Depth |
| 资源释放 | 析构函数 `~CustomRenderPass()` | `IDisposable.Dispose()` |

## 项目结构

| 路径 | 内容 |
|------|------|
| `Assets/Scenes/SampleScene.unity` | 场景 |
| `Assets/Scenes/Script/` | Render Feature 脚本 + 触发扫描的 MonoBehaviour |
| `Assets/Scenes/Shader/` | 扫描后处理 Shader + GPU Instancing 地面标记 Shader |
| `Assets/Scenes/Particles/` | 三种颜色的地形标记粒子变体 |

## 使用

1. 克隆仓库，用 Unity Hub 打开项目
2. 打开 `Assets/Scenes/SampleScene.unity`
3. 运行，按空格键触发扫描

## 致谢

- [FengLvv — 用Unity实现死亡搁浅中的扫描效果](https://zhuanlan.zhihu.com/p/697271173)：原版实现与教程

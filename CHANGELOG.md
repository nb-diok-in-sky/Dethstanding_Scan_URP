# 更新日志 · Death Stranding Scan URP

---

## [已完成]

### 2026-05-11 · 初始提交
- 搭建 URP 项目框架
- 实现 Scan.shader 全屏后处理：头部扫描线、同心圆扫描线、Sobel 深度描边、黑色过渡带
- 实现 ScanFeatures.cs：自定义 Renderer Feature + Render Pass，DOTween 驱动扫描动画
- 实现地形标记系统：批量射线检测 + GPU Instancing 绘制 + 粒子对象池
- 实现 DrawMark.shader：标记渲染
- 实现 ActiveScan.cs：空格触发扫描

### 2026-05-11 · 文档
- 提交脚本解释、README 案例分析、知识点汇总

### 2026-05-12 · 文档补充
- 补回遗失的案例截图

### 2026-05-16 · 优化
- 性能与可读性优化
- 更新函数文档注释

### 2026-06-10 · 调参文档
- 新增 `调参文档.md`，列出全部可调参数、范围、效果说明

---

## [下一步计划]

### ~~P0 · 算法改进：法线 Sobel 描边~~ [搁置]
- 用户判断：全面法线描边会导致所有物体从地面"扣出来"，失去承载关系。保留深度 Sobel 即可，后续如有具体场景需要再单独处理

### P1 · 视觉改进：噪声扰动 [已完成 · 2026-06-10]
- 引入噪声纹理，用 `posWS.xz` 采样，对 `distanceToCenter` 加偏移
- 扫描线边缘产生不规则抖动，视觉更接近原版

### P2 · 性能优化：ParticleSystem 缓存 [已完成 · 2026-06-10]
- 用 `Dictionary<GameObject, ParticleSystem>` 在 `FillPool` 时一次性缓存组件引用
- `ShootParticle` 和 `ReturnPool` 改为从缓存直接取，消除运行时 GetComponent 开销

### P3 · 代码清理：修复硬编码常量 [已完成 · 2026-06-10]
- `smoothstep` 中的硬编码数字改为使用 `#define` 常量，统一管理

### ~~P4 · 性能优化：减少 Interpolator 数量~~ [取消]
- 全屏 pass 只有 3 个顶点，硬件插值 9 组 UV 的开销几乎为零
- 挪到片段着色器反而增加 200 万像素 × 8 次加法，得不偿失
- 当前写法已经是全屏 pass 下的最优方案

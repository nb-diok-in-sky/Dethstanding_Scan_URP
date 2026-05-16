这个脚本专门用于处理扫描线条的基本参数与点位选择

scanColorHead; //头部扫描颜色
scanColor;//第二个扫描的颜色
outlineWidth;//描边宽度
outlineBrightness;// 描边的软硬度
outlineStarDistance;//
scanLineInterval;//第二个扫描线
scanLineWidth;//第二个扫描线的宽度
scanLineBrightness;//第二个扫描线的软硬度
scanRange;//第二个扫描线的范围
scanCenterWS; //扫描中心的ws值
headScanLineDistance; //第一条扫描线距离
headScanLineWidth;  //第一条扫描线的宽度
headScanLineBrightness; //第一条扫描线的软硬值



以及NDC反透视除法用于从屏幕坐标中获取真正的世界坐标
这个shader里面会存放Sobel描边效果用来计算物体描边



顶点着色器

NDC反透视除法：
从屏幕坐标转化回世界坐标再

通过之前的深度图 和屏幕的UV来确定每一个点在屏幕上的坐标

1、解除归一化
将uv.x 和 uv.y 的范围转化到-1——1 拿去乘以投影平面的z值  （uv.x*2-1,uv.y*2-1）*_ProjectionParams 
2、反投影空间除法 
3、裁剪空间求法
4、将裁剪空间变成世界空间

Sobel描边算法:
UV点周围8个点的uv深度求出、通过判断二者之间的深度差，来确定中间是否有边缘


片段着色器
在这里需要处理：
1、头部扫描线的宽度、线条软硬程度、线条颜色、范围
2、头部扫描线略后面一点的扫描线的颜色、线条软硬成都、线条颜色、范围
3、  2中扫描线靠近物体内部的略深的颜色、范围
4、扫描线后面的描边线条的颜色、粗细、线条软硬程度以及是否进行描边


纳

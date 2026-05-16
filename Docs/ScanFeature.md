
ScanFeature.cs
这个函数为主要的核心
他会将Scan里面的参数传给URP管线进行渲染

URP渲染管线：
有以下方法必须实现（继承ScriptableRenderPass的需要做的）：
Create：脚本初次时调用的函数
Excute：每帧调用的函数

创建： Marks结构体
内含： 内含此时标记的位置  以及标记的类型




StartScan方法：
当按下空格执行的方法
在这里设定每次生成的扫描线效果的基本参数   判断是否处于可以进行扫描的状态
最后生成地形标记   （使用GenerateTerrainMarks）

GenerateTerrainMarks（Transform player）

这个方法用来配置各个粒子的位置、种类以及生成的概率
配置射线的位置



ShootParticle（Vector3 position,Vector3 normal,Transform, int index = 3）方法
在这个函数内部设置好粒子标志的类型
调用对象池进行取出以及存入逻辑

FillPool方法
将粒子存储进对象池内

ReturnPool(GameObject go,Queue<GameObject> pool)

这个方法用来将取出的粒子对象存回对象池中


然后是自定义渲染Pass

在这里配置GPU Instanding 的材质球的具体参数

Execute方法
配置给GPU的任务清单（加上脏标志判断）
手动回收内存

Craete方法： 
创建好对象池
声明需要计算的粒子总数

AddRenderPass方法
每一帧自动调用CustomRenderPass中的Execute方法

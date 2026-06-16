using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;



public class ScanFeature : ScriptableRendererFeature
{
    //首先是要使参数可以进行便利的调节，所以需要一个统一管理的地方
    //于是我们创建setting类 用来在外部可以进行调整参数 类似于propertyes
    [System.Serializable]
    public class Settings
    {
        //用来调整渲染队列位于透明物体之后 也就是后处理阶段
        public RenderPassEvent renderEvent = RenderPassEvent.BeforeRenderingTransparents;
        public Material scanMaterial;//声明材质球变量名

        [Header("一、颜色")]
        [ColorUsage(true, true)] public Color scanColorHead = Color.blue;
        [ColorUsage(true, true)] public Color scanColor = Color.blue;

        [Header("二、头部扫描线")]
        [Range(0f, 30f)] public float headScanLineDistance = 8f;
        [Range(0f, 5.0f)] public float headScanLineWidth = 1f;
        [Range(0.1f, 5.0f)]public float runRate = 3.5f;

        [Header("三、同心圆扫描线")]
        [Range(0f,5.0f)]public float scanLineInterval = 1f;
        [Range(0f,3.0f)]public float scanLineWidth = 1f;
        //然后是比较动态的参数
        [Range(0f, 3.0f)] public float scanLineBrightness = 1f;
        [Range(0f, 50.0f)] public float scanRange = 1f;

        [Header("四、描边")]
        [Range(0f,2.0f)]public float outlineWidth = 0.1f;
        [Range(0f, 3.0f)] public float outlineBrightness = 1f;
        [Range(5.0f, 40.0f)] public float outlineStarDistance = 30f;

        [Header("五、噪声扰动")]
        public Texture2D _NoiseEdge;//这个用来存入noise纹理用来扰动扫描中线段的边缘纹理
        [Range(0.0f, 40.0f)] public float noiseStrength = 1.0f;   //扫描效果的强度
        public float noiseSize = 1.0f;//这个是用来调整采样边缘noise扰动的尺寸

        [Header("六、遮罩与渐变")]
        [Range(0f, 1f)] public float blackBandIntensity = 0.5f; //黑色过渡带浓度
        [Range(0.001f, 0.1f)] public float depthMaskDecay = 0.01f; //深度遮罩衰减速率
        [Range(1f, 30f)] public float outlineTransitionWidth = 10f; //描边出现的过渡宽度
        [Range(0f, 20f)] public float centerFadeoutStart = 3f; //中心渐变起始距离
        [Range(0f, 30f)] public float centerFadeoutEnd = 6f; //中心渐变结束距离

        [Header("七、扫描中心")]
        public Vector3 scanCenterWS = new Vector3(123.05f, 36.3f, 147.86f);

        [Header("八、地形标记")]
        //下面是四个标志
        public Material markMaterial;
        public GameObject markParticle1;
        public GameObject markParticle2;
        public GameObject markParticle3;//这是三个射线标记点
        [Header("九、扫描动画节奏")]
        [Range(10f, 100f)] public float rushTargetDistance = 40f;   // 第一段冲刺停在哪
        [Range(0.05f, 1f)] public float rushDuration = 0.3f;        // 第一段冲刺持续多少秒
        [Range(0f, 2f)] public float stallDuration = 0.4f;        // 停滞多少秒
        [Range(0.5f, 5f)] public float advanceDuration = 2.5f;     // 第三段继续前进多少秒


    }

    public Settings settings = new Settings();
    static ScanFeature _instance;
    static bool _marksDirty = false; //这个标记是用于优化上传数据的   标记这一次的脏数据

    //下面是对象池的放置
    static Queue<GameObject> _pool1 = new Queue<GameObject>();
    static Queue<GameObject> _pool2 = new Queue<GameObject>();
    static Queue<GameObject> _pool3 = new Queue<GameObject>();
    const int POOL_SIZE = 100;//池子的粒子总数
    static Dictionary< GameObject, ParticleSystem> _psCache = new Dictionary<GameObject, ParticleSystem>();
    // _psCache 用来缓存 对象池的子物体引用 存完了直接取就可以了 输入GameObject 直接引出对应的 ParticleSystem 

  
 


    //新建一个CustomRenderPass 
    CustomRenderPass _myPass;
    protected override void Dispose(bool ifDispose)  //这里声明一个内存销毁机制
    {
        _myPass?.CleanUp();
    }


    readonly static int ScanColorHead = Shader.PropertyToID("scanColorHead");
    readonly static int ScanColor = Shader.PropertyToID("scanColor");



    readonly static int OutlineWidth = Shader.PropertyToID("outlineWidth");
    readonly static int OutlineBrightness = Shader.PropertyToID("outlineBrightness");
    readonly static int OutlineStarDistance = Shader.PropertyToID("outlineStarDistance");


    readonly static int ScanLineWidth = Shader.PropertyToID("scanLineWidth");
    readonly static int ScanLineInterval = Shader.PropertyToID("scanLineInterval");
    readonly static int ScanLineBrightness = Shader.PropertyToID("scanLineBrightness");
    readonly static int ScanRange = Shader.PropertyToID("scanRange");


    readonly static int HeadScanLineWidth = Shader.PropertyToID("headScanLineWidth");
    readonly static int HeadScanLineDistance = Shader.PropertyToID("headScanLineDistance");
    readonly static int runRate = Shader.PropertyToID("runRate");
    readonly static int HeadScanLineBrightness = Shader.PropertyToID("headScanLineBrightness");
    readonly static int ScanCenterWS = Shader.PropertyToID("scanCenterWS");
    readonly static int _NoiseEdge = Shader.PropertyToID("_NoiseEdge");
    readonly static int noiseSize = Shader.PropertyToID("noiseSize");//这个是用来调整noise贴图的采样尺寸的
    readonly static int  noiseStrength = Shader.PropertyToID( "noiseStrength");
    readonly static int BlackBandIntensity = Shader.PropertyToID("blackBandIntensity");
    readonly static int DepthMaskDecay = Shader.PropertyToID("depthMaskDecay");
    readonly static int OutlineTransitionWidth = Shader.PropertyToID("outlineTransitionWidth");
    readonly static int CenterFadeoutStart = Shader.PropertyToID("centerFadeoutStart");
    readonly static int CenterFadeoutEnd = Shader.PropertyToID("centerFadeoutEnd");
    readonly static int ColorAlpha = Shader.PropertyToID("colorAlpha");//这个是用于调节地形标记的参数

    static bool canScan = true;
    static bool showMark = false;
    static Tween markTween;

    static List<int> triggerIndices = new System.Collections.Generic.List<int>();//  这里声明一处 之后就不用重复new来进行调用了



    public static void ExecuteScan(Transform player)
    {   //  执行扫描的方法
        StartScan(player);
    }

    static void StartScan(Transform player)
    {
        if (!canScan)
        {
            return;
        }
        canScan = false;
        showMark = true;

        // 万一上一个mark还没消失，手动取消
        markTween?.Kill();
        var scanCenter = player.position - player.forward * 2;

        var material = _instance.settings.scanMaterial;
        var markMaterial = _instance.settings.markMaterial;

        material.SetVector(ScanCenterWS, scanCenter);

        // 控制扫描线前进
        material.SetFloat(HeadScanLineDistance, 4);

        var seq = DOTween.Sequence();
        seq.Append(material.DOFloat(_instance.settings.rushTargetDistance, HeadScanLineDistance, _instance.settings.rushDuration).SetEase(Ease.InSine));
        seq.AppendInterval(_instance.settings.stallDuration);
        seq.Append(material.DOFloat(250.0f, HeadScanLineDistance, _instance.settings.advanceDuration).SetEase(Ease.OutSine));
        seq.Insert(_instance.settings.rushDuration + _instance.settings.stallDuration, material.DOFloat(5, ScanRange, 1.5f).SetEase(Ease.InSine));
        seq.onComplete += () => { canScan = true; };


        // 随着距离前进，扫描范围变大
        material.SetFloat(ScanRange, 1);
     
        // 控制扫描线和最前方的扫描线颜色颜色
        material.SetFloat(ScanLineBrightness, 0.3f);
        material.SetFloat(HeadScanLineBrightness, 0);
        material.DOFloat(1, ScanLineBrightness, 0.2f).SetDelay(0.25f);
        material.DOFloat(1, HeadScanLineBrightness, 0.1f).SetDelay(0.25f);
        material.DOFloat(0, ScanLineBrightness, 0.5f).SetDelay(2.25f).SetEase(Ease.Linear);
        material.DOFloat(0, HeadScanLineBrightness, 0.5f).SetDelay(2.25f).SetEase(Ease.Linear);

        // 控制轮廓
        material.SetFloat(OutlineBrightness, 1);
        material.SetFloat(OutlineStarDistance, 1f);
        material.DOFloat(30,OutlineStarDistance,1f).SetEase(Ease.InCubic);
        material.DOFloat(0, OutlineBrightness, 0.5f).SetDelay(2.25f).SetEase(Ease.Linear);
        
        // 控制地形标记的透明度
        markMaterial.SetFloat(ColorAlpha, 0);
        markMaterial.DOFloat(1, ColorAlpha, 1f);
        markTween = markMaterial.DOFloat(0, ColorAlpha, 1f).SetDelay(7);
        markTween.onComplete += () => {
            showMark = false;
        };

        //生成地形标记
        GenerateTerrainMarks(player);
    }

    static ProfilerMarker _generateTerrainMarks = new ProfilerMarker("GenerateTerrainMarks");

    struct Marks
    {
        public Vector3 markPosition;
        public int markCategory;
    }

    static Marks[] _marks;  //这个存储的是每一个标记的数据
    const int horizentalCount = 70;//标记的最多横向的列数
    const int verticalCount = 50;//标记的最多的向前的方向的列数
    const float gridStep = 0.5f;//两个点之间的距离
    


    static void ShootParticle(Vector3 position, Vector3 normal,Transform transform , int index = 3)
    {
        float distanceToCamera01 = Vector3.Distance(position, transform.position) / 20 + 0.5f;
       

        Queue<GameObject> pool;//创建对象池 
        switch (index) {//根据射线类型来进行对象池数据选择
            default:
                pool = _pool1;
        break;
            case 2:
                pool = _pool2;
        break;
            case 3: 
                pool = _pool3;
                break;
        }
        if (pool.Count == 0) return;//对象池没有粒子了就返回等待粒子填充
        GameObject instance = pool.Dequeue();//将对象池内部数据实例化
        instance.SetActive(true);//设置粒子可见
        var ps = _psCache[instance]; //这里使用的是Dictionar进行查表 输入粒子的类型，返回对应的ParticalSystem
        ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);//停止现有的播放
        ps.Play(true);//开始播放

        instance.transform.position = position;//传入粒子播放数据
        instance.transform.localScale = Vector3.one * Random.Range(0.5f,1.5f) *distanceToCamera01;//这里设置主体的缩放的大小
        instance.transform.GetChild(0).localScale =Vector3.one* Random.Range(2f,5f) * distanceToCamera01;// 这里设置子对象的缩放大小
        ReturnPool(instance,pool).Forget();//执行此程序的时候自动进行下一个 不用等待执行完毕  在下一步执行的过程中会自动 里面设置了等待的
        //等待里面预定好了的时间自动结束后就自动进行执行里面的方法  同时执行这个方法的后面的方法
    }


    //这里是创建回收池子物体的机制
    static async UniTaskVoid ReturnPool(GameObject go, Queue<GameObject> pool)
    {
        await UniTask.Delay(3000);
        var ps = _psCache[go];
        if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        go.SetActive(false);
        pool.Enqueue(go);
    }




    static void  GenerateTerrainMarks(Transform player)
    {_generateTerrainMarks.Begin();

        //每次扫描之前先清空数组 保证数据干净
        Array.Clear(_marks, 0, _marks.Length);
        var forward = player.forward;
        var right = player.right;
        Transform transform = Camera.main.transform;
        int LayerRoad = LayerMask.GetMask("Scan", "Road");
        int LayerScan = LayerMask.GetMask("Scan");

        //将撒点的初始位置顶在角色头顶的后方 中心点
        Vector3 position = player.position + Vector3.up * 100 - forward * 2;//将射线产生的中心位置调整到后方 
        int totalCount = horizentalCount * verticalCount; //这是3500现在
        var commands = new NativeArray<RaycastCommand>(totalCount,Allocator.TempJob);//存好射线检测的指令
        var results = new NativeArray<RaycastHit>(totalCount,Allocator.TempJob);//射线检测的结果

        for (int i = 0; i < verticalCount; i++)
        {
            for (int j = 0; j < horizentalCount; j++)
            {
                //以当前玩家中心点为中点，向四周扩散来采样
             float OffsetVertical = (i - verticalCount/2f) *gridStep;// 面朝方向会移动的点的数量
             float OffsetHorizental = (j - horizentalCount / 2f) *gridStep; //侧面会移动的点的数量 
             Vector3 rayCastPos = position +forward * OffsetVertical + right * OffsetHorizental;
                //使用中心点位进行偏移，左右两边的位移通过OffsetHorizental来控制
             int idx = i * horizentalCount + j; //由于i相对j在嵌套循环内部增长的次数会更少  所以可以通过i*列数 并且增加偏移来得到所有的点。这里代表的是 他选取的第n个点  
                                                //比如说如果一行70个 那么他的第二行 第一列 就是第71个顶点 究其原因是因为mark数组以及  GPU comeBuffer只能接受一维数组 所以要把二位的坐标转换成一维数组

                commands[idx] = new RaycastCommand( rayCastPos, Vector3.down,new QueryParameters(LayerRoad, false, QueryTriggerInteraction.Collide),300);
                    //安排射线点将射线点的方向 位置等等信息存储进数组   
            }
        }
        var handle = RaycastCommand.ScheduleBatch(commands, results, 64); //一次性发射所有的粒子 分配给每个核心每条核心处理64个核心   用3500除以64就可以得出每条核心需要计算的射线总量
        handle.Complete(); //等待所有射线都发射完毕，再进行下一步

        triggerIndices.Clear(); // 复用同一个List，0GC//由于在第一阶段我们只做了一次射线的准备，原版本有两次射线发射，所以我们需要进行二次射线进行准备
        //在这一阶段 我们需要找到带有Trigger碰撞体的真正的路 "Road"

        for (int i = 0; i < totalCount; i++)
        {
            var hit = results[i];
            var collider = hit.collider;

            if (hit.collider == null)
            {
                _marks[i].markCategory = -1; //将没打到的点标记为-1 意思是这个点是空的 啥也没打到
                continue; }

            if (collider.isTrigger)
                triggerIndices.Add(i);//如果这一个射线打中了可碰撞体 存储下这个射线的索引，以便后续调用
            
            else if (hit.normal.y < 0.75f)//这些if else都是用打中点的法线方向来判定此时物体表面斜度，通过斜度来判断此时应该是什么标记
            {
                _marks[i].markCategory = 3;
                if (Random.Range(0f, 1f) < 0.3f)//这里就是概率计算 减少标记生成的概率
                {
                    _marks[i].markPosition = hit.point;
                    ShootParticle(hit.point, hit.normal, transform, 3);
                }
            }
            else if (hit.normal.y < 0.85f)
            {
                _marks[i].markCategory = 2;
                _marks[i].markPosition = hit.point;

                if (Random.Range(0f, 1f) < 0.0003f)
                {
                    ShootParticle(hit.point, hit.normal, transform, 2);

                }
            }
            else
            {
                _marks[i].markCategory = 1;
                _marks[i].markPosition = hit.point;
                if (Random.Range(0f, 1f) < 0.0002)
                {
                    ShootParticle(hit.point, hit.normal, transform, 1);
                }
            }
        }
                //循环后进行下一次射线检测数据储备阶段
            if (triggerIndices.Count > 0 ) {//若在上一阶段存储了数据索引 则触发下列指令

                var commands2 = new NativeArray<RaycastCommand>(triggerIndices.Count,Allocator.TempJob);
                var results2 = new NativeArray<RaycastHit>(triggerIndices.Count, Allocator.TempJob); //配置新的射线数据预缓存

                for (int i = 0; i< triggerIndices.Count;i++)
                {
                    commands2[i] = new RaycastCommand(commands[triggerIndices[i]].from,Vector3.down,new QueryParameters(LayerScan,false,QueryTriggerInteraction.Ignore),300);
                }//这里存储的都是上一次射线打中了碰撞体的射线

                var handle2 = RaycastCommand.ScheduleBatch(commands2, results2, 32);
                handle2.Complete();

                for (int i = 0; i < triggerIndices.Count; i++) { 
                    int idx = triggerIndices[i];//将刚刚拿到的碰撞到碰撞体的射线的索引拿出来
                    _marks[idx].markCategory = 0;//将他们的标记统统设置成0 
                    _marks[idx].markPosition = results2[i].point;//给予位置

                }

                commands2.Dispose();
                results2.Dispose();//垃圾回收

            }
         commands.Dispose();
         results.Dispose();//垃圾回收

        _marksDirty = true;//数据更新后 将脏标记标记上 防止之后进行重复上传
        _generateTerrainMarks.End();

    }


    //自定义渲染pass
    class CustomRenderPass : ScriptableRenderPass    //ScriptableRenderPass就是自定义的渲染步骤  可以通过继承这个类来自由插入自己的渲染步骤
    {
        //使用RTHandle 来存储相机的颜色和深度缓冲区

        RTHandle _cameraColor;  //RT的意思是RenderTexture   而Handle是句柄 RTHandle就是一个可以被渲染的纹理的引用 而非纹理本身   URP会自动重新分配纹理大小 所以不用RenderTexrure
        RTHandle _cameraDepth;
     
        MaterialPropertyBlock _matProp;
        

        string _passName;
        Settings settings;

        GraphicsBuffer _graphicsBuffer;
        GraphicsBuffer.IndirectDrawIndexedArgs[] _commandData;
        GraphicsBuffer _computeBuffer; //这个是一块GPU显存上面的缓冲区域，是沟通CPU和GPU之间的桥梁
        //初始化类的时候传入材质

        Mesh mesh;

        public void CleanUp()
        {
            _graphicsBuffer?.Dispose();
            _computeBuffer?.Dispose();
        }


        public CustomRenderPass(Settings settings)//构造函数在此
        {
            _graphicsBuffer = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 1, GraphicsBuffer.IndirectDrawIndexedArgs.size);
            _commandData = new GraphicsBuffer.IndirectDrawIndexedArgs[1];
            _computeBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, horizentalCount * verticalCount, sizeof(float) * 4);
            _matProp = new MaterialPropertyBlock();//这里是创建了一个材质属性的数据包 里面即将存储一大批不同的数据  构造函数
                



            mesh = new Mesh   //mesh类就是一堆顶点组成的网格形状
            {
                vertices = new Vector3[6],
                uv = new[] {
               new Vector2(0, 0),
               new Vector2(1,1),
               new Vector2(0,1),
               new Vector2(0,0),
               new Vector2(1,0),
               new Vector2(1,1),
                },
                triangles = new[] { 0, 1, 2, 3, 4, 5 }
            };

            var scanMaterial = settings.scanMaterial;

            scanMaterial.SetColor(ScanColorHead, settings.scanColorHead);
            scanMaterial.SetColor(ScanColor, settings.scanColor);
            scanMaterial.SetFloat(OutlineWidth, settings.outlineWidth);
            scanMaterial.SetFloat(OutlineBrightness, settings.outlineBrightness);
            scanMaterial.SetFloat(OutlineStarDistance, settings.outlineStarDistance);


            scanMaterial.SetFloat(ScanLineWidth, settings.scanLineWidth);
            scanMaterial.SetFloat(ScanLineInterval, settings.scanLineInterval);
            scanMaterial.SetFloat(ScanLineBrightness, settings.scanLineBrightness);
            scanMaterial.SetFloat(ScanRange, settings.scanRange);
            scanMaterial.SetFloat(runRate,settings.runRate);
            scanMaterial.SetFloat(HeadScanLineDistance, settings.headScanLineDistance);
            scanMaterial.SetFloat(HeadScanLineWidth, settings.headScanLineWidth);

            scanMaterial.SetVector(ScanCenterWS, settings.scanCenterWS);
            scanMaterial.SetTexture(_NoiseEdge   , settings._NoiseEdge );//传入noise纹理 用来扰动扫描中线段的边缘纹理
            scanMaterial.SetFloat(noiseStrength,settings.noiseStrength );// //传入线段边缘noise效果的强度
            scanMaterial.SetFloat(noiseSize,settings.noiseSize );
            scanMaterial.SetFloat(BlackBandIntensity, settings.blackBandIntensity);
            scanMaterial.SetFloat(DepthMaskDecay, settings.depthMaskDecay);
            scanMaterial.SetFloat(OutlineTransitionWidth, settings.outlineTransitionWidth);
            scanMaterial.SetFloat(CenterFadeoutStart, settings.centerFadeoutStart);
            scanMaterial.SetFloat(CenterFadeoutEnd, settings.centerFadeoutEnd);

            _passName = "ScanEffect";
            this.settings = settings;
        }

        //在执行Pass之前执行的方法  用来构造渲染目标和清除状态
        //同样用来创建临时RT
        //如果为空 则会渲染到激活的rt上

        public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
        {
            //获得颜色缓冲区 存储到——cameraColor里面
            _cameraColor = renderingData.cameraData.renderer.cameraColorTargetHandle;
            _cameraDepth = renderingData.cameraData.renderer.cameraDepthTargetHandle;

        }



        public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
        {
                
            if (renderingData.cameraData.camera.cameraType != CameraType.Game) return;
            if (settings.scanMaterial == null) return;

            //新建一个  CommandBuffer
            //CommandBufferPool.Get()  会从一个池子里面获取 CommandBuffer，如果池里面没有可用的CommandBuffer 就会重新建一个
            CommandBuffer cmd = CommandBufferPool.Get(name: _passName);//这个cmd就是一个清单 接下来会往里面塞入CPU要GPU做的事情



            //创建一个frame debugger的作用域
            using (new ProfilingScope(cmd, new ProfilingSampler(cmd.name)))
            {
                Blitter.BlitCameraTexture(cmd, _cameraDepth, _cameraColor, settings.scanMaterial, 0);//往cmd里面塞深度图 和颜色缓冲 然后使用scanmaterial 也就是shader scan 里面的 第0个pass来处理
                // 具体意思是给cmd(CommandBuffer）写入如下指令： 将传入的cameraDepth传进scanMaterial(Scan材质) 调用scan的第0个Pass 然后把里面片段着色器的color返回值拿过来，然后赋值给_cameraColor
                //实际上啥也没干 只是给GPU的待做清单写上了这样一条指令
                if (showMark)
                {
                    cmd.SetRenderTarget(_cameraColor, _cameraDepth);//给cmd写入一个这样的指令：
                    //给cmd添加指令： 颜色数据就传入_cameraColor,深度数据就传入_CameraDepth
                    
                    _matProp.Clear();
                    if (_marksDirty)
                    {
                        _computeBuffer.SetData(_marks);//将需要存进刚刚的数据包里面的数据拷贝，把他们从CPU内存拷贝到GPU显存
                                                       //这些数据包含的是  每个标志的具体位置 和 他们标志的类型
                        _marksDirty = false;

                    }

                    _matProp.SetBuffer("markBuffer", _computeBuffer);//将_computerBuffer里面的数据输入到DrawMark.shader这个shader里面的一个叫markBuffer的变量里面  
                  
                    _commandData[0].indexCountPerInstance = 6;
                    _commandData[0].instanceCount = horizentalCount * verticalCount;
                    _graphicsBuffer.SetData(_commandData);  //告诉图像缓冲区 每次渲染一个单位需要使用6个顶点 而总共需要渲染3500个这样的单位
                    cmd.DrawMeshInstancedIndirect(mesh, 0, settings.markMaterial, 0, _graphicsBuffer, 0, _matProp);
                }
            }
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();
            CommandBufferPool.Release(cmd);

        }




    }
    /*************************************************************************/






    //当RendererFeature被创建、激活、改变参数时调用create函数
    public override void Create()
    {
        if (settings.scanMaterial == null) return;//如果
        if (!Application.isPlaying) return;//如果不是游戏模式就不会执行


        _marks = new Marks[horizentalCount * verticalCount];//因为有 这么多的需要渲染的单位 所以建立了这么多个数组

        _myPass = new CustomRenderPass(settings);
        _instance = this;

        //create函数里面应该放置的是一些需要声明的Pass实例  这里放置的是自己手搓的一个渲染Pass
        //
        //以及只需要制作一次的准备活动 比如说做一个数组



        FillPool(_pool1, _instance.settings.markParticle1, POOL_SIZE);
        FillPool(_pool2, _instance.settings.markParticle2, POOL_SIZE);//在这里初始就创建好对象池
        FillPool(_pool3, _instance.settings.markParticle3, POOL_SIZE);

    }



    static void FillPool(Queue<GameObject> pool,GameObject prefab,int cout) {//fillpool方法的添加 里面要求输入对象池 需要填进去的物体  池子里面能放多少东西
  //解释一下这些传入的参数  传入参数 Pool 这是要填入东西的目标池子
  //                        prefab  是要存入对象池的物体的类型 这里填写的是预制体
                        //cout 里面填写对象池的数量 总共对象池里面可以有几个物体  这在接下来会把他的放进来
        for (int i = 0; i<cout; i++) {

            var go = Instantiate(prefab);   //Instantiate 是unity内置 复制方法  将prefab 的数据完全塞入go里面  这样prefab的数据就直接给到go了
            go.SetActive(false);//默认设置不可见  
            _psCache.Add( go , go.GetComponentInChildren<ParticleSystem>(true));
            pool.Enqueue(go);   //将go粒子存储进对象池内
        }

    }




    public override void SetupRenderPasses(ScriptableRenderer renderer, in RenderingData renderingData)
    {
        if (settings.scanMaterial == null) return;

        if (!Application.isPlaying) return;

        if (renderingData.cameraData.cameraType == CameraType.Game)
        {
            _myPass.renderPassEvent = settings.renderEvent;//这个是用来调整渲染队列的
            //声明一下自己需要使用深度缓冲区
            _myPass.ConfigureInput(ScriptableRenderPassInput.Depth);

        }

    }


    //这个方法是对每一个相机调用一次 用来注入ScriptableRenderPass
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (settings.scanMaterial == null) return;
        if (!Application.isPlaying) return;

        //注入CustomRenderPass 这样每一帧就会调用CustomRenderPass的Execute()方法
        renderer.EnqueuePass(_myPass);   //CustomRenderPass会自带Execute方法 之前把他拿去重写了 每一帧自动去调用它



    }

}
//URP管线的完整生命周期———— create - SetupRenderPasses -  AddRenderPasses  -  每一帧执行Pass

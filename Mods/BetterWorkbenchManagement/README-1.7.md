# Better Workbench Management — 非官方 1.7 维护版

原条目 935982361，作者 Falconne。原订阅目录未修改。

从已安装 1.6.1.3 DLL 恢复源码并重编译为 .NET 10。修复 GetCarriedCount 的 HarmonyTranspiler 标记、精确方法匹配及私有 Hook 定位，并适配 SpawnedPawnsInFaction(Faction)。保留账单及 WorldComponent 类型和序列化字段。21 处补丁目标、私有反射字段均核对，直接接口无缺失。

目标：RimWorld 1.7.4977 rev1248，程序集版本 1.7.9782.37458。程序集版本为 .NET 10，引用游戏自带兼容层和外部 Harmony 3，不打包旧引擎或 Harmony DLL。纯 XML 模组无需 Harmony。

未启动游戏或进行游戏内测试；静态检查不能保证存档和模组组合均兼容。停用原版，启用本版；未修改 ModsConfig.xml。

原有存档类型和字段名保留。若游戏因独立 packageId 提示模组列表不同，需要自行确认后加载；请先备份存档。

Source 中保留本次使用的源码或原始资料。C# 重建：dotnet build Source/ImprovedWorkbenches.csproj -c Release（需 .NET 10 SDK，可指定 RimWorldDir/HarmonyPath）。


#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 一键生成 ALL IN 专属的 6 个事件资源，并挂进场景的事件池。
/// 菜单：Tools/GH2026/生成 ALL IN 事件
/// </summary>
public static class AllInContentBuilder
{
    const string Dir = "Assets/Resources/Events";

    [MenuItem("Tools/GH2026/生成 ALL IN 事件")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Resources", "Events");

        var made = new List<MarketEventDefinition>
        {
            Make("all_work_honest", "老实赚钱很老实吧", 1,
                Kurumi.Core.AllEffect.WorkOnly, 20f,
                "今天只能打工，但每一份工都是二十倍工资。",
                "【今日头条】打工人的黄金一夜：只要肯干，时薪翻二十倍。",
                "群里都在传：今天别碰股票，老老实实刷盘子都能发财。",
                "邮件：公司临时加薪，今天出勤按二十倍结算。",
                "私聊：别翻牌了，去打工。"),

            Make("all_work_boring", "老实赚钱很枯燥吧", 1,
                Kurumi.Core.AllEffect.VolatilityMultiplier, 2f,
                "今天不折腾，只安安静静赚点钱——但市场会折腾你。",
                "【市场提示】今天波动加倍，涨得更多，也跌得更狠。",
                "群里：今天这盘子有点抖，坐稳了。",
                "邮件：风控提醒，本日波动幅度放大一倍。",
                "私聊：今天要么翻倍，要么腰斩，没有中间态。"),

            Make("all_silence", "唯有沉默", 1,
                Kurumi.Core.AllEffect.NoFlip, 2f,
                "今天不能翻牌，时间照常流逝，涨跌幅度翻倍。",
                "【官方公告】今日交易静默，禁止一切牌面操作。",
                "群里：今天谁翻牌谁是狗。",
                "邮件：系统维护，今日翻牌功能关闭。",
                "私聊：忍一天，别手贱。"),

            Make("all_fly_up", "飞起来", 1,
                Kurumi.Core.AllEffect.ForcedFlipDelta, 50f,
                "今天第一次翻牌固定 +50%。",
                "【快讯】神秘资金入场，首笔交易直接起飞。",
                "群里：今天第一张牌稳赚五十个点，冲！",
                "邮件：内幕消息，今天首翻必涨五十。",
                "私聊：第一张牌闭眼翻，+50%。"),

            Make("all_step_up", "步步高升", 1,
                Kurumi.Core.AllEffect.ForcedFlipThree, 15f,
                "今天前三次翻牌都固定上涨。",
                "【喜报】连续利好落地，今日前三笔交易全部上涨。",
                "群里：前三张牌都是红的，别浪费。",
                "邮件：连续三次利好安排好了，放心翻。",
                "私聊：前三次稳涨，后面看你本事。"),

            Make("all_ground", "可以撑地了", 1,
                Kurumi.Core.AllEffect.ForcedFlipDelta, 100f,
                "今天第一次翻牌固定 +100%。",
                "【爆炸新闻】撑地式利好，首翻直接翻倍。",
                "群里：今天第一张牌 +100%，就一次，抓紧。",
                "邮件：特批利好，今日首翻收益翻倍。",
                "私聊：第一张牌 +100%，翻完就收手。"),
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"[AllIn] 已生成 {made.Count} 个 ALL IN 事件到 {Dir}");

        WirePools(made);
    }

    /// <summary>把新事件塞进场景里 MarketEventController 的插入池，避免重复添加。</summary>
    static void WirePools(List<MarketEventDefinition> events)
    {
        var controller = Object.FindAnyObjectByType<MarketEventController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogWarning("[AllIn] 当前场景没有 MarketEventController，事件资源已建好但没挂进池子。");
            return;
        }

        var so = new SerializedObject(controller);
        var prop = so.FindProperty("insertPool");
        if (prop == null)
        {
            Debug.LogWarning("[AllIn] 找不到 insertPool 字段。");
            return;
        }

        var existing = new HashSet<MarketEventDefinition>();
        for (int i = 0; i < prop.arraySize; i++)
        {
            var obj = prop.GetArrayElementAtIndex(i).objectReferenceValue as MarketEventDefinition;
            if (obj != null) existing.Add(obj);
        }

        foreach (var e in events)
        {
            if (existing.Contains(e)) continue;
            int idx = prop.arraySize;
            prop.InsertArrayElementAtIndex(idx);
            prop.GetArrayElementAtIndex(idx).objectReferenceValue = e;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(controller);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        Debug.Log($"[AllIn] 已把 {events.Count} 个事件挂进插入池。");
    }

    static MarketEventDefinition Make(string id, string name, int duration,
        Kurumi.Core.AllEffect effect, float param,
        string bulletin, string news, string chat, string mail, string dm)
    {
        string path = $"{Dir}/{id}.asset";
        var data = AssetDatabase.LoadAssetAtPath<MarketEventDefinition>(path);
        bool isNew = data == null;
        if (isNew) data = ScriptableObject.CreateInstance<MarketEventDefinition>();

        data.eventId = id;
        data.isTrueEvent = true;
        data.crossesDays = false;
        data.allModeOnly = true;
        data.nodes = new[]
        {
            new MarketEventDefinition.Node
            {
                id = 1,
                parentId = 0,
                duration = Mathf.Max(1, duration),
                upChancePoints = 0f,
                upMagnitudePoints = 0f,
                downMagnitudePoints = 0f,
                allEffect = effect,
                allParam = param,
                headline = name,
                bulletinBody = bulletin,
                news = news,
                chat = chat,
                mail = mail,
                dm = dm
            }
        };

        if (isNew) AssetDatabase.CreateAsset(data, path);
        else EditorUtility.SetDirty(data);

        return data;
    }
}
#endif

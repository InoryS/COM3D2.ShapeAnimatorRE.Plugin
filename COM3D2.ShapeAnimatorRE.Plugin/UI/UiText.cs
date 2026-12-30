namespace COM3D2.ShapeAnimatorRE.Plugin.UI;

public enum UiLanguage
{
    Chinese,
    Japanese,
    English
}

/// <summary>
///     插件界面多语言文本（简体中文 / 日语 / 英语）。
/// </summary>
public static class UiText
{
    private static UiLanguage Current =>
        ShapeAnimatorPlugin.LanguageConfig != null
            ? ShapeAnimatorPlugin.LanguageConfig.Value
            : UiLanguage.Chinese;

    public static string ColumnName => Current switch
    {
        UiLanguage.Japanese => "名前",
        UiLanguage.English => "Name",
        _ => "名称"
    };

    public static string ColumnKey => Current switch
    {
        UiLanguage.Japanese => "キー名",
        UiLanguage.English => "Shapekey",
        _ => "形态键名"
    };

    public static string NoMaidHint => Current switch
    {
        UiLanguage.Japanese => "有効なメイドが見つかりません",
        UiLanguage.English => "No active maid found",
        _ => "当前场景未检测到有效角色"
    };

    public static string AllMaids => Current switch
    {
        UiLanguage.Japanese => "全キャラ",
        UiLanguage.English => "All Maids",
        _ => "全部角色"
    };

    public static string AssignNormal => Current switch
    {
        UiLanguage.Japanese => "通常指定",
        UiLanguage.English => "Index",
        _ => "序号指定"
    };

    public static string AssignName => Current switch
    {
        UiLanguage.Japanese => "名前指定",
        UiLanguage.English => "By Name",
        _ => "姓名指定"
    };

    public static string AssignId => Current switch
    {
        UiLanguage.Japanese => "ID指定",
        UiLanguage.English => "By GUID",
        _ => "GUID指定"
    };

    public static string GroupNone => Current switch
    {
        UiLanguage.Japanese => "グループなし",
        UiLanguage.English => "No Group",
        _ => "取消分组"
    };

    public static string GroupMaster => Current switch
    {
        UiLanguage.Japanese => "マスター",
        UiLanguage.English => "Set Master",
        _ => "设为主控"
    };

    public static string GroupNew => Current switch
    {
        UiLanguage.Japanese => "新規グループ",
        UiLanguage.English => "New Group",
        _ => "新建分组"
    };

    public static string GroupDelete => Current switch
    {
        UiLanguage.Japanese => "グループ削除",
        UiLanguage.English => "Delete Group",
        _ => "解散分组"
    };

    public static string Reverse => Current switch
    {
        UiLanguage.Japanese => "反転",
        UiLanguage.English => "Invert",
        _ => "反转"
    };

    public static string TimerSetting => Current switch
    {
        UiLanguage.Japanese => "タイマー設定",
        UiLanguage.English => "Timer",
        _ => "定时器设置"
    };

    public static string ActionTime => Current switch
    {
        UiLanguage.Japanese => "実行時間",
        UiLanguage.English => "Run",
        _ => "运行时间"
    };

    public static string ActionInterval => Current switch
    {
        UiLanguage.Japanese => "実行間隔",
        UiLanguage.English => "Wait",
        _ => "间隔时间"
    };

    public static string WaitValueLabel => Current switch
    {
        UiLanguage.Japanese => "待機中の値",
        UiLanguage.English => "Wait Val",
        _ => "等待时的值"
    };

    public static string WaitZero => Current switch
    {
        UiLanguage.Japanese => "左端(0)",
        UiLanguage.English => "Zero",
        _ => "归零"
    };

    public static string WaitPoint => Current switch
    {
        UiLanguage.Japanese => "基準点へ",
        UiLanguage.English => "Point",
        _ => "回基准点"
    };

    public static string Disable => Current switch
    {
        UiLanguage.Japanese => "無効化",
        UiLanguage.English => "Off",
        _ => "禁用"
    };

    public static string Enable => Current switch
    {
        UiLanguage.Japanese => "有効化",
        UiLanguage.English => "On",
        _ => "启用"
    };

    public static string Delete => Current switch
    {
        UiLanguage.Japanese => "削除",
        UiLanguage.English => "Del",
        _ => "删除"
    };

    public static string Add => Current switch
    {
        UiLanguage.Japanese => "追加",
        UiLanguage.English => "Add",
        _ => "添加"
    };

    public static string Reload => Current switch
    {
        UiLanguage.Japanese => "設定復元",
        UiLanguage.English => "Reload",
        _ => "恢复配置"
    };

    public static string Save => Current switch
    {
        UiLanguage.Japanese => "設定保存",
        UiLanguage.English => "Save",
        _ => "保存配置"
    };

    public static string MsgAdded => Current switch
    {
        UiLanguage.Japanese => "追加完了",
        UiLanguage.English => "Added",
        _ => "已添加"
    };

    public static string MsgReloaded => Current switch
    {
        UiLanguage.Japanese => "復元完了",
        UiLanguage.English => "Reloaded",
        _ => "已恢复"
    };

    public static string MsgSaved => Current switch
    {
        UiLanguage.Japanese => "保存完了",
        UiLanguage.English => "Saved",
        _ => "已保存"
    };

    public static string MsgDeleted => Current switch
    {
        UiLanguage.Japanese => "削除完了",
        UiLanguage.English => "Deleted",
        _ => "已删除"
    };

    public static string FilterAll => Current switch
    {
        UiLanguage.Japanese => "全部表示",
        UiLanguage.English => "Show All",
        _ => "显示全部"
    };

    public static string FilterNormal => Current switch
    {
        UiLanguage.Japanese => "通常表示",
        UiLanguage.English => "Index Only",
        _ => "仅序号指定"
    };

    public static string FilterId => Current switch
    {
        UiLanguage.Japanese => "ID表示",
        UiLanguage.English => "GUID Only",
        _ => "仅GUID指定"
    };

    public static string FilterName => Current switch
    {
        UiLanguage.Japanese => "名前表示",
        UiLanguage.English => "Name Only",
        _ => "按姓名筛选"
    };

    public static string ConfirmDeletePrompt(string name) => Current switch
    {
        UiLanguage.Japanese => $"{name}\nを削除しますか？",
        UiLanguage.English => $"Delete \"{name}\"?",
        _ => $"确定要删除 \"{name}\" 吗？"
    };

    public static string Yes => Current switch
    {
        UiLanguage.Japanese => "はい",
        UiLanguage.English => "Yes",
        _ => "是"
    };

    public static string No => Current switch
    {
        UiLanguage.Japanese => "いいえ",
        UiLanguage.English => "No",
        _ => "否"
    };

    public static string ParamSpeed => Current switch
    {
        UiLanguage.Japanese => "速さ",
        UiLanguage.English => "Speed",
        _ => "速度"
    };

    public static string ParamPhase => Current switch
    {
        UiLanguage.Japanese => "位相",
        UiLanguage.English => "Phase",
        _ => "相位"
    };

    public static string ParamRange => Current switch
    {
        UiLanguage.Japanese => "幅",
        UiLanguage.English => "Range",
        _ => "范围"
    };

    public static string ParamBase => Current switch
    {
        UiLanguage.Japanese => "基準点",
        UiLanguage.English => "Base",
        _ => "基准点"
    };

    public static string ParamHelpButton => Current switch
    {
        UiLanguage.Japanese => "説明",
        UiLanguage.English => "Help",
        _ => "说明"
    };

    public static string ParamHelpAnim => Current switch
    {
        UiLanguage.Japanese =>
            "速度：アニメの進む速さ。大きいほど速く、0 で停止します。\n" +
            "幅：シェイプキー値の変化範囲（0~1）。0 で変化なし、1 で 0~1 全体。\n" +
            "基準点：変化範囲の位置（0~1）。0 で 0 側、1 で 1 側。例：幅 0.5・基準点 0.5 → 変化 0.25~0.75。幅 1 のとき基準点は影響しません。",
        UiLanguage.English =>
            "Speed: how fast the animation advances. Higher is faster; 0 stops it.\n" +
            "Range: how much the shapekey value changes (0~1). 0 = no change, 1 = full 0~1.\n" +
            "Base: where that range sits (0~1). 0 hugs 0, 1 hugs 1; e.g. Range 0.5 + Base 0.5 -> 0.25~0.75. Base has no effect when Range is 1.",
        _ =>
            "速度：动画推进的快慢，越大越快，0 表示停止推进。\n" +
            "范围：形态键值的变化范围（0~1）。0 表示不变，1 表示覆盖整个 0~1。\n" +
            "基准点：变化区间的位置（0~1）。0 贴近 0，1 贴近 1；如幅度 0.5 + 基准点 0.5 → 变化 0.25~0.75。幅度为 1 时基准点无影响。"
    };

    public static string ParamHelpGroup => Current switch
    {
        UiLanguage.Japanese =>
            "位相：マスターとの位相差（-1~1）。0 で同期、0.5 で半周期ずれ（ほぼ逆相）。\n" +
            "幅：従動シェイプキーの変化範囲（0~1）。0 で変化なし、1 で 0~1 全体。\n" +
            "基準点：変化範囲の位置（0~1）。0 で 0 側、1 で 1 側。例：幅 0.5・基準点 0.5 → 変化 0.25~0.75。幅 1 のとき基準点は影響しません。",
        UiLanguage.English =>
            "Phase: offset from the master animation (-1~1). 0 = in sync, 0.5 = half a cycle apart (roughly opposite).\n" +
            "Range: how much this shapekey changes (0~1). 0 = no change, 1 = full 0~1.\n" +
            "Base: where that range sits (0~1). 0 hugs 0, 1 hugs 1; e.g. Range 0.5 + Base 0.5 -> 0.25~0.75. Base has no effect when Range is 1.",
        _ =>
            "相位：与主控动画的相位差（-1~1）。0 与主控同步，0.5 错开半个周期（大致反向）。\n" +
            "范围：从动形态键的变化范围（0~1）。0 表示不变，1 表示覆盖整个 0~1。\n" +
            "基准点：变化区间的位置（0~1）。0 贴近 0，1 贴近 1；如幅度 0.5 + 基准点 0.5 → 变化 0.25~0.75。幅度为 1 时基准点无影响。"
    };

    public static string SearchLabel => Current switch
    {
        UiLanguage.Japanese => "検索:",
        UiLanguage.English => "Find:",
        _ => "搜索:"
    };

    public static string PartAll => Current switch
    {
        UiLanguage.Japanese => "すべて",
        UiLanguage.English => "All",
        _ => "全部"
    };

    public static string PartAccessories => Current switch
    {
        UiLanguage.Japanese => "アクセ全般",
        UiLanguage.English => "All Acc",
        _ => "全部配件"
    };

    public static string NoMatchingKeys => Current switch
    {
        UiLanguage.Japanese => "該当するキーがありません",
        UiLanguage.English => "No matching shapekeys",
        _ => "无匹配的形态键"
    };

    public static string GetSlotDisplayName(string slotCategory)
    {
        if (string.IsNullOrEmpty(slotCategory))
            return slotCategory ?? string.Empty;

        var key = slotCategory.ToLowerInvariant();
        return Current switch
        {
            UiLanguage.Japanese => key switch
            {
                "body" => "体",
                "head" => "顔/頭",
                "eye" => "目",
                "hairf" => "前髪",
                "hairr" => "後髪",
                "hairs" or "hairs_2" => "横髪",
                "hairt" or "hairt_2" => "エクステ",
                "hairaho" => "アホ毛",
                "wear" => "トップス",
                "skirt" => "ボトムス",
                "onepiece" => "ワンピース",
                "mizugi" or "mizugi_top" or "mizugi_buttom" => "水着",
                "panz" => "パンツ",
                "slip" => "スリップ",
                "bra" => "ブラ",
                "stkg" => "靴下",
                "shoes" => "靴",
                "headset" => "ヘッドドレス",
                "glove" => "手袋",
                "outerwear" => "アウター",
                "jacket" => "ジャケット",
                "vest" => "ベスト",
                "shirt" => "シャツ",
                "megane" => "眼鏡",
                "kubiwa" => "首輪",
                "acchat" or "acchat_2" => "帽子",
                "acchead" or "acchead_2" => "頭アクセ",
                "accface" => "顔アクセ",
                "acchana" => "鼻",
                "accha" => "歯/口",
                "acckubi" or "acckubiwa" => "首アクセ",
                "accheso" => "へそ",
                "accude" or "accude_2" => "腕",
                "accashi" or "accashi_2" => "足",
                "accsenaka" => "背中",
                "accshippo" => "尻尾",
                "acckoshi" => "腰",
                "accmimir" => "右耳",
                "accmimil" => "左耳",
                "accnipr" => "右乳首",
                "accnipl" => "左乳首",
                "accanl" => "アナル",
                "accvag" => "前穴",
                "accxxx" => "局部アクセ",
                "handitemr" => "右手",
                "handiteml" => "左手",
                "chikubi" => "乳首",
                "underhair" => "アンダーヘア",
                _ => slotCategory
            },
            UiLanguage.English => slotCategory,
            _ => key switch
            {
                "body" => "身体",
                "head" => "头部/脸",
                "eye" => "眼睛",
                "hairf" => "前发",
                "hairr" => "后发",
                "hairs" or "hairs_2" => "侧发",
                "hairt" or "hairt_2" => "发束",
                "hairaho" => "呆毛",
                "wear" => "上衣",
                "skirt" => "裙子/下装",
                "onepiece" => "连衣裙",
                "mizugi" or "mizugi_top" or "mizugi_buttom" => "泳装",
                "panz" => "内裤",
                "slip" => "衬裙",
                "bra" => "胸罩",
                "stkg" => "袜子",
                "shoes" => "鞋子",
                "headset" => "头饰",
                "glove" => "手套",
                "outerwear" => "外套",
                "jacket" => "夹克",
                "vest" => "马甲",
                "shirt" => "衬衫",
                "megane" => "眼镜",
                "kubiwa" => "项圈",
                "acchat" or "acchat_2" => "帽子",
                "acchead" or "acchead_2" => "头饰件",
                "accface" => "面部配饰",
                "acchana" => "鼻饰",
                "accha" => "口/齿饰",
                "acckubi" or "acckubiwa" => "颈饰",
                "accheso" => "肚脐饰",
                "accude" or "accude_2" => "臂饰",
                "accashi" or "accashi_2" => "腿饰",
                "accsenaka" => "背饰",
                "accshippo" => "尾巴",
                "acckoshi" => "腰饰",
                "accmimir" => "右耳饰",
                "accmimil" => "左耳饰",
                "accnipr" => "右乳饰",
                "accnipl" => "左乳饰",
                "accanl" => "后庭饰",
                "accvag" => "私处饰",
                "accxxx" => "accxxx",
                "handitemr" => "右手道具",
                "handiteml" => "左手道具",
                "chikubi" => "乳头",
                "underhair" => "阴毛",
                _ => slotCategory
            }
        };
    }

    public static string[] GetAnimeTypeLabels() => Current switch
    {
        UiLanguage.Japanese => new[]
        {
            "アニメなし", "増加", "減少", "反復", "ランダム",
            "両端遅・中間速", "両端速・中間遅", "イーズアウト", "イーズイン", "スプリング減衰"
        },
        UiLanguage.English => new[]
        {
            "Static", "Increase", "Decrease", "Repeat", "Random",
            "Slow-Fast-Slow", "Fast-Slow-Fast", "Ease Out", "Ease In", "Spring"
        },
        _ => new[]
        {
            "无动画", "递增", "递减", "往复", "随机",
            "两头慢中间快", "两头快中间慢", "缓出曲线", "缓入曲线", "弹簧阻尼"
        }
    };
}

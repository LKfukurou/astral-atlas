using StarAtlas.Models;

namespace StarAtlas.Services;

/// <summary>
/// Builds the complete flagship sample world 「星海遗典 · 示例世界」 showcasing EVERY StarAtlas feature:
/// - 5 interconnected characters (including mentor Orion) with FreeDoc chapters, custom attributes, Skill/Item cards &amp; Hierarchy tree
/// - 7 rich relationships (bidirectional, one-way, dashed secret ties)
/// - All 7 Lore categories (势力组织 / 种族生灵 / 技能秘术 / 器物道具 / 地理疆域 / 能力体系 / 文化民俗) with bidirectional wiki links
/// - 3 Faction Calendars (银穹星历 / 旧帝国皇历 / 自由航盟历) with manual overrides
/// - 2 Eras + 6 Mainline chronicle events (continuing the story through Mist Harbor) + 2 parallel IF-Branch events
/// - 3 Hand-Drawn Parchment Maps (1 main continent + 2 drill-down regional sub-maps) with Lore bindings, Character Home/Residence pins,
///   Event wax-seal bindings, 2 invisible region Anchors, and 3 antique hand-tinted Faction Territories!
/// </summary>
public static class SampleWorldBuilder
{
    public static WorldProject Build()
    {
        // ==================== 1. MULTI-FACTION CALENDARS ====================
        var calStar = new WorldCalendar
        {
            Id = "cal_star", Name = "银穹星历", FactionName = "银穹观星台",
            Prefix = "星历 ", NegativePrefix = "星历前 ", Suffix = " 年",
            YearOffset = 0, Color = "#D9B66B",
            Description = "以初代星盘崩裂之夜为元年的通用星海纪年。"
        };
        var calEmpire = new WorldCalendar
        {
            Id = "cal_empire", Name = "旧帝国皇历", FactionName = "赤铜议会 / 旧帝国",
            Prefix = "帝历 ", NegativePrefix = "建国前 ", Suffix = " 年",
            YearOffset = 412, Color = "#F06A7B",
            Description = "沿用自浮岛时代之前的古老帝国建元，比星历早 412 年。"
        };
        var calGuild = new WorldCalendar
        {
            Id = "cal_guild", Name = "自由航盟历", FactionName = "无归航盟",
            Prefix = "航历 ", NegativePrefix = "起航前 ", Suffix = " 年",
            YearOffset = -180, Color = "#5EEAD4",
            Description = "以自由港「风帆栈桥」立盟之年为起点的云海自由纪年。"
        };

        // ==================== 2. ALL 7 LORE CATEGORIES ====================
        // 2a. 种族生灵 (4)
        var raceStarborn = new LoreEntry
        {
            Id = "lore_race_starborn", Title = "星裔混血", Category = "种族生灵", AccentColor = "#D9B66B",
            Summary = "继承了旧纪元观星先民血脉的稀少族群，虹膜常带星砂微光。",
            Content = "星裔天生对星辉频率有着极高敏锐度，无需借助大型仪轨便能听见星石低语；代价是体能较常人脆弱，且更易在星轨逆行之夜产生记忆回响。"
        };
        raceStarborn.Attributes.Add(new CustomFieldItem { Label = "平均寿命", Value = "约 120 年" });
        raceStarborn.Attributes.Add(new CustomFieldItem { Label = "主要聚居地", Value = "天极浮岛 · 银穹高塔" });
        raceStarborn.Attributes.Add(new CustomFieldItem { Label = "种族天赋", Value = "星辉高亲和 / 记忆星象读解" });

        var raceHuman = new LoreEntry
        {
            Id = "lore_race_human", Title = "人类", Category = "种族生灵", AccentColor = "#6E8EFB",
            Summary = "云海诸岛分布最广的族群，以适应力与工艺创造力著称。",
            Content = "人类虽无先天星辉亲和，但凭炼金铭文与飞艇航海术，在破碎的浮空群岛间撑起了庞大的商贸与护航网络。"
        };
        raceHuman.Attributes.Add(new CustomFieldItem { Label = "平均寿命", Value = "约 80 年" });
        raceHuman.Attributes.Add(new CustomFieldItem { Label = "主要聚居地", Value = "云海各浮空城邦与自由港" });

        var raceAutomaton = new LoreEntry
        {
            Id = "lore_race_automaton", Title = "人偶造物（自律星核）", Category = "种族生灵", AccentColor = "#F06A7B",
            Summary = "以古代赤金星核驱动的精密炼金造物，拥有独立人格与漫长记忆。",
            Content = "旧纪元末期工匠的巅峰杰作，身躯由秘银骨架与陶瓷外甲构成，唯有星核彻底熄灭才会终结生命。"
        };
        raceAutomaton.Attributes.Add(new CustomFieldItem { Label = "平均寿命", Value = "视星核余量而定（数百年以上）" });
        raceAutomaton.Attributes.Add(new CustomFieldItem { Label = "主要聚居地", Value = "雾港地下十二钟楼" });

        var raceWinged = new LoreEntry
        {
            Id = "lore_race_winged", Title = "风翎族（羽翼亚人）", Category = "种族生灵", AccentColor = "#5EEAD4",
            Summary = "天生能感知云海气流的轻盈族群，多担任云海邮差与瞭望手。",
            Content = "耳侧与肩胛生有微光羽饰，对气压变化极其敏感，被自由航盟视为风暴中的活体罗盘。"
        };
        raceWinged.Attributes.Add(new CustomFieldItem { Label = "平均寿命", Value = "约 95 年" });
        raceWinged.Attributes.Add(new CustomFieldItem { Label = "种族天赋", Value = "气流聆听 / 高空平衡感" });

        // 2b. 势力组织 (3)
        var facObservatory = new LoreEntry
        {
            Id = "lore_fac_observatory", Title = "银穹观星台", Category = "势力组织", AccentColor = "#D9B66B",
            Summary = "悬于天极浮岛之巅的古老学术圣地，掌管星象历法与秘录禁书。",
            Content = "观星司议会世代守护着三座旋转黄铜浑天仪，以「银穹星历」为全云海校准星潮与航期。自大导师奥利安于苍白星陨之夜失踪后，圣堂高塔由末代观星司莱拉勉力维系。"
        };
        facObservatory.Attributes.Add(new CustomFieldItem { Label = "政体 / 性质", Value = "学派议会 / 秘仪圣堂" });
        facObservatory.Attributes.Add(new CustomFieldItem { Label = "总部 / 首都", Value = "天极浮岛 · 银穹高塔" });
        facObservatory.Attributes.Add(new CustomFieldItem { Label = "采用历法", Value = "银穹星历" });
        facObservatory.Attributes.Add(new CustomFieldItem { Label = "核心理念", Value = "观星知命，守望诸岛浮空平衡" });

        var facGuild = new LoreEntry
        {
            Id = "lore_fac_guild", Title = "无归航盟", Category = "势力组织", AccentColor = "#5EEAD4",
            Summary = "由自由飞艇船长、云海邮差与流浪护卫组成的松散互助同盟。",
            Content = "航盟内部不问出身，只认一条铁律——绝不在风暴中抛弃发出求救信号灯的同行船只。总部设在东境自由港「风帆栈桥」，垄断了云海七成以上的民间信使与商路护航。"
        };
        facGuild.Attributes.Add(new CustomFieldItem { Label = "政体 / 性质", Value = "自由航海行会联盟" });
        facGuild.Attributes.Add(new CustomFieldItem { Label = "总部 / 首都", Value = "自由港「风帆栈桥」" });
        facGuild.Attributes.Add(new CustomFieldItem { Label = "采用历法", Value = "自由航盟历" });
        facGuild.Attributes.Add(new CustomFieldItem { Label = "核心理念", Value = "风帆所至，皆为自由航域" });

        var facCouncil = new LoreEntry
        {
            Id = "lore_fac_council", Title = "赤铜议会", Category = "势力组织", AccentColor = "#F06A7B",
            Summary = "盘踞雾港的炼金工坊与旧帝国遗老联盟，垄断精密星核工艺。",
            Content = "赤铜议会至今沿用「旧帝国皇历」，暗中搜集各地散落的初代星盘残片，推进名为「逆轨计划」的宏大实验，企图以强行重启初代星盘的代价终结浮岛坠落危机。"
        };
        facCouncil.Attributes.Add(new CustomFieldItem { Label = "政体 / 性质", Value = "炼金寡头议会" });
        facCouncil.Attributes.Add(new CustomFieldItem { Label = "总部 / 首都", Value = "雾港地下「十二钟楼」" });
        facCouncil.Attributes.Add(new CustomFieldItem { Label = "采用历法", Value = "旧帝国皇历" });
        facCouncil.Attributes.Add(new CustomFieldItem { Label = "核心理念", Value = "以精密机械重铸失落的旧穹秩序" });

        // 2c. 地理疆域 (5 — 全部与三张手绘舆图的城邦/地标/锚点双向绑定!)
        var geoObservatory = new LoreEntry
        {
            Id = "lore_geo_observatory_isle", Title = "天极浮岛 · 银穹高塔", Category = "地理疆域", AccentColor = "#D9B66B",
            Summary = "矗立于大陆中枢群山之巅的白色圣城与三环青铜浑天仪圣堂。",
            Content = "天极浮岛是大陆海拔最高的星辉汇聚点，四周群山如屏，山谷清溪环绕。高塔顶部日夜旋转着旧纪元留存的巨型黄铜星盘模型；地底秘库曾封存着七枚初代星盘核心之一。"
        };
        geoObservatory.Attributes.Add(new CustomFieldItem { Label = "所属势力", Value = "银穹观星台" });
        geoObservatory.Attributes.Add(new CustomFieldItem { Label = "地理特征", Value = "中央高山圣城 · 终年星雾缭绕" });
        geoObservatory.Attributes.Add(new CustomFieldItem { Label = "著名地标", Value = "三环浑天仪圣堂 / 银穹禁书库" });

        var geoMistHarbor = new LoreEntry
        {
            Id = "lore_geo_mist_harbor", Title = "雾港 · 十二钟楼", Category = "地理疆域", AccentColor = "#F06A7B",
            Summary = "盘踞西境深水峡湾的蒸汽炼金大港，海雾终年不散，地下藏有十二座巨型赤铜钟楼。",
            Content = "雾港既是西境最繁忙的矿石与星核贸易口岸，也是赤铜议会的真正腹地。港湾外侧船桅林立，而在峭壁与码头之下，十二座以水力与星核驱动的巨型钟楼日夜轰鸣，星历 294 年的雾港撤离事件亦爆发于此。"
        };
        geoMistHarbor.Attributes.Add(new CustomFieldItem { Label = "所属势力", Value = "赤铜议会" });
        geoMistHarbor.Attributes.Add(new CustomFieldItem { Label = "地理特征", Value = "西境深海峡湾 · 终年蒸汽海雾" });
        geoMistHarbor.Attributes.Add(new CustomFieldItem { Label = "著名地标", Value = "十二钟楼地下工坊 / 旧帝国沉船湾" });

        var geoSailPier = new LoreEntry
        {
            Id = "lore_geo_sail_pier", Title = "自由港 · 风帆栈桥", Category = "地理疆域", AccentColor = "#5EEAD4",
            Summary = "东境海峡畔的繁华商贸要塞，无归航盟总部与云海邮局所在地。",
            Content = "整座城邦依湾而建，数十座木石栈桥探入碧波，停泊着来自各地的轻帆商船与风帆艇。每逢星潮放灯节，风帆栈桥的灯火会一路绵延至东海灯塔，是旅人与流浪者最安心的避风港。"
        };
        geoSailPier.Attributes.Add(new CustomFieldItem { Label = "所属势力", Value = "无归航盟" });
        geoSailPier.Attributes.Add(new CustomFieldItem { Label = "地理特征", Value = "东境暖流海湾 · 商道枢纽" });

        var geoLighthouse = new LoreEntry
        {
            Id = "lore_geo_oath_lighthouse", Title = "断誓灯塔", Category = "地理疆域", AccentColor = "#6E8EFB",
            Summary = "孤悬于北境峭壁岬角的旧帝国退役航标塔，如今是凯伦·灰烬的守望居所。",
            Content = "塔身由黑玄武岩砌成，顶端的星石航灯因年久失修只剩微弱幽蓝火光。星历 304 年初风之月，莱拉在希尔薇的引路下于风暴夜叩响塔门，正式拉开了「苍穹寻星录」的序幕。"
        };
        geoLighthouse.Attributes.Add(new CustomFieldItem { Label = "驻守者", Value = "凯伦·灰烬" });
        geoLighthouse.Attributes.Add(new CustomFieldItem { Label = "地理特征", Value = "北境风蚀岬角 · 风暴观测哨" });

        var geoSunkenAbyss = new LoreEntry
        {
            Id = "lore_geo_sunken_abyss", Title = "星陨裂谷 · 遗忘古林", Category = "地理疆域", AccentColor = "#A78BFA",
            Summary = "旧帝国倾覆时星盘残片坠落砸出的古老禁林，林中遗迹至今保留着星辉记忆回响。",
            Content = "这片位于西北群山与针叶林海交界处的古老秘境常年笼罩着星尘微雾，寻常罗盘在此会剧烈倒转。正是这里，莱拉用「溯光」星象仪首次捕捉到了失踪导师奥利安留下的星轨残影。"
        };
        geoSunkenAbyss.Attributes.Add(new CustomFieldItem { Label = "危险等级", Value = "高危 · 星蚀磁暴区" });
        geoSunkenAbyss.Attributes.Add(new CustomFieldItem { Label = "关键线索", Value = "导师奥利安的星轨残影与第二枚星盘坐标" });

        // 2d. 技能秘术 (4)
        var skillWeave = new LoreEntry
        {
            Id = "lore_skill_weave", Title = "星轨编织", Category = "技能秘术", AccentColor = "#D9B66B",
            Summary = "借由星象仪将残留于空间中的记忆光影重新编织具象。",
            Content = "通过调谐残存的星辉粒子，能够短暂重现过去七十二小时内发生在某地的声音与残影，也可在危急时刻化为折光星幕阻挡攻击。"
        };
        skillWeave.Attributes.Add(new CustomFieldItem { Label = "品阶", Value = "秘传 · 四阶星术" });
        skillWeave.Attributes.Add(new CustomFieldItem { Label = "消耗 / 代价", Value = "大量精神力，过度使用会引发短时失明" });
        skillWeave.Attributes.Add(new CustomFieldItem { Label = "媒介", Value = "折叠星象仪或纯星石" });

        var skillExtinguish = new LoreEntry
        {
            Id = "lore_skill_extinguish", Title = "熄星斩", Category = "技能秘术", AccentColor = "#6E8EFB",
            Summary = "以体内星蚀余烬灌注重剑，强行斩断异化星力流向的禁断剑技。",
            Content = "一击之内可将目标周身的星辉护盾与狂暴晶兽核心强行“熄灭”，但每次施展都会让使用者的星蚀结晶向上蔓延半寸。"
        };
        skillExtinguish.Attributes.Add(new CustomFieldItem { Label = "品阶", Value = "禁技 · 破魔剑术" });
        skillExtinguish.Attributes.Add(new CustomFieldItem { Label = "消耗 / 代价", Value = "加速左臂星蚀晶化" });

        var skillRebuild = new LoreEntry
        {
            Id = "lore_skill_rebuild", Title = "星核重构", Category = "技能秘术", AccentColor = "#F06A7B",
            Summary = "解析并重组破碎星石与炼金齿轮结构的高阶工艺秘术。",
            Content = "能在指尖展开赤金炼成阵，瞬间修补受损义肢、机关造物乃至残缺星盘零件。"
        };
        skillRebuild.Attributes.Add(new CustomFieldItem { Label = "品阶", Value = "宗师 · 古代炼金术" });

        var skillWindWhisper = new LoreEntry
        {
            Id = "lore_skill_wind", Title = "云潮听风术", Category = "技能秘术", AccentColor = "#5EEAD4",
            Summary = "风翎族独有的高空气流感应技，可在十里外察觉风暴与隐形飞艇尾流。",
            Content = "借由耳侧微光羽饰捕捉细微气压涟漪，在雷暴与迷雾中开辟出唯一的无风安全航道。"
        };
        skillWindWhisper.Attributes.Add(new CustomFieldItem { Label = "品阶", Value = "血脉天赋 · 航海秘技" });
        skillWindWhisper.Attributes.Add(new CustomFieldItem { Label = "消耗 / 代价", Value = "极低，但在无风地下洞窟失效" });

        // 2e. 器物道具 (4)
        var itemAstrolabe = new LoreEntry
        {
            Id = "lore_item_astrolabe", Title = "折叠星象仪「溯光」", Category = "器物道具", AccentColor = "#D9B66B",
            Summary = "导师奥利安失踪前留给莱拉的黄铜多环星象仪，内嵌一小块初代星盘碎晶。",
            Content = "平日可折叠成掌心大小的怀表挂饰；展开后三道刻满星语的黄铜星环会自行悬浮旋转，在靠近其他星盘核心时发出微弱金鸣。"
        };
        itemAstrolabe.Attributes.Add(new CustomFieldItem { Label = "品阶 / 稀有度", Value = "传承圣遗物" });
        itemAstrolabe.Attributes.Add(new CustomFieldItem { Label = "器物类型", Value = "星术法器 / 导航仪" });
        itemAstrolabe.Attributes.Add(new CustomFieldItem { Label = "核心效果", Value = "增幅星轨编织、感应百里内的星盘残片" });

        var itemSword = new LoreEntry
        {
            Id = "lore_item_sword", Title = "铭文重剑「熄灯人」", Category = "器物道具", AccentColor = "#6E8EFB",
            Summary = "缠满褪色抑星符布的旧帝国制式重剑，剑脊刻有残缺护航誓词。",
            Content = "剑身沉重却极为耐受高浓度星蚀冲击，解开符布后能引导凯伦体内的星烬发动「熄星斩」。"
        };
        itemSword.Attributes.Add(new CustomFieldItem { Label = "品阶 / 稀有度", Value = "精良军工 · 改" });
        itemSword.Attributes.Add(new CustomFieldItem { Label = "器物类型", Value = "双手铭文重剑" });

        var itemCore = new LoreEntry
        {
            Id = "lore_item_core", Title = "初代星盘核心（残片）", Category = "器物道具", AccentColor = "#A78BFA",
            Summary = "维系旧纪元大陆浮空的七枚秘宝之一，蕴含改写星轨的伟力。",
            Content = "相传由旧纪元众星工匠以坠星之心铸成，每一枚核心都铭刻着一段被抹去的世界坐标。"
        };
        itemCore.Attributes.Add(new CustomFieldItem { Label = "品阶 / 稀有度", Value = "神话核心" });

        var itemSkiff = new LoreEntry
        {
            Id = "lore_item_skiff", Title = "微型风帆艇「白羽三号」", Category = "器物道具", AccentColor = "#5EEAD4",
            Summary = "希尔薇亲手改装的轻量单桅云海邮艇，配备静音星辉尾翼。",
            Content = "虽然载重有限，却能在险峻峡湾与十二钟楼的排雾管道间灵活穿梭，曾多次载着主角团逃出赤铜议会封锁网。"
        };
        itemSkiff.Attributes.Add(new CustomFieldItem { Label = "品阶 / 稀有度", Value = "手工定制 · 航盟特改" });
        itemSkiff.Attributes.Add(new CustomFieldItem { Label = "器物类型", Value = "高速云海风帆艇" });

        // 2f. 能力体系 (1)
        var loreResonance = new LoreEntry
        {
            Id = "lore_resonance", Title = "星辉共鸣与星蚀", Category = "能力体系", AccentColor = "#6E8EFB",
            Summary = "贯穿世界的核心力量法则：以精神调谐星石频率，过度共鸣则会招致晶化反噬。",
            Content = "【星辉共鸣】\n凡体内具有星辉亲和者，皆可通过星象仪、铭文器或炼金星核引导游离星力。\n\n【星蚀代价】\n强行超载星辉时，体表会浮现淡青色星晶纹路并逐渐夺走体温与记忆。唯有初代星盘完整重鸣，方有彻底平息星蚀之望。"
        };

        // 2g. 文化民俗 (1)
        var loreCulture = new LoreEntry
        {
            Id = "lore_culture_starnight", Title = "星潮放灯节", Category = "文化民俗", AccentColor = "#F59E0B",
            Summary = "每年霜降之月，云海诸岛与自由航盟放飞黄铜星灯、祈愿航路平安与怀念失落故人的传统盛典。",
            Content = "每逢霜降之月满月夜，无论天极高塔还是风帆栈桥，人们都会将写有心愿或故人姓名的羊皮纸塞入微型星灯，顺着上升云潮放飞至天穹。\n\n传说若星灯在穿过云海潮汐航眼时仍未熄灭，远方的故人便能听见纸上的低语。"
        };
        loreCulture.Attributes.Add(new CustomFieldItem { Label = "节庆时间", Value = "每年霜降之月十七日（恰为莱拉生辰）" });
        loreCulture.Attributes.Add(new CustomFieldItem { Label = "盛行区域", Value = "自由港风帆栈桥 · 天极浮岛 · 东海航域" });

        // Bidirectional Lore ↔ Lore links (Wiki cross-references!)
        geoObservatory.LinkedLoreIds.Add(facObservatory.Id);
        geoObservatory.LinkedLoreIds.Add(itemAstrolabe.Id);
        geoMistHarbor.LinkedLoreIds.Add(facCouncil.Id);
        geoMistHarbor.LinkedLoreIds.Add(itemCore.Id);
        geoSailPier.LinkedLoreIds.Add(facGuild.Id);
        geoSailPier.LinkedLoreIds.Add(loreCulture.Id);
        geoSunkenAbyss.LinkedLoreIds.Add(loreResonance.Id);
        geoSunkenAbyss.LinkedLoreIds.Add(itemCore.Id);
        loreCulture.LinkedLoreIds.Add(geoSailPier.Id);
        loreCulture.LinkedLoreIds.Add(geoObservatory.Id);

        // ==================== 3. 5 CHARACTERS (WITH HIERARCHY, FREEDOC, LOADOUT) ====================
        var c5 = new CharacterProfile
        {
            Id = "char_orion", Name = "奥利安·银冕", Title = "失踪的大观星导师", Alias = "白银守望者",
            Gender = "男", Age = "48 岁（失踪时）",
            Race = raceStarborn.Title, RaceLoreId = raceStarborn.Id,
            Faction = facObservatory.Title, FactionLoreId = facObservatory.Id,
            Birthday = "长夜之月 1 日 · 司辰座", ThemeColor = "#CBD5E1",
            Appearance = "银白长发披肩，眼尾留有经年凝视星轨留下的浅淡金纹；常穿镶嵌黄铜刻度纽扣的旧观星司礼袍。",
            Personality = "温厚深沉、习惯独自背负沉重秘密，宁可让世人误解也不愿让弟子卷入灭世真相。",
            Abilities = "当代唯一能同时操控三座浑天仪的大星术师，也是「星轨编织」的集大成者。",
            Background = "莱拉的授业恩师，曾与维斯珀在旧纪元遗迹研究中有过短暂合作。三年前「苍白星陨」之夜察觉赤铜议会即将强行触发星盘逆轨，遂孤身携核心线索深入星陨裂谷，自此音讯全无。",
            Quote = "若群星终将陨落，至少让我先替后来者挡住第一道寒风。",
            HierarchyRole = "银穹观星台大导师",
            GraphX = 360, GraphY = 85
        };
        c5.Tags.Add("失踪导师"); c5.Tags.Add("关键伏笔"); c5.Tags.Add("旧日盟友");
        c5.CustomFields.Add(new CustomFieldItem { Label = "身高", Value = "181 cm" });
        c5.CustomFields.Add(new CustomFieldItem { Label = "遗留线索", Value = "「溯光」星象仪内藏的裂谷坐标" });
        c5.LinkedSkills.Add(new CharacterCardLink { LoreId = skillWeave.Id, CustomNote = "宗师级 · 创始改良者" });
        c5.LinkedItems.Add(new CharacterCardLink { LoreId = itemCore.Id, CustomNote = "曾封存核心并藏匿真相" });
        c5.FreeDocSections.Add(new CharacterDocSection
        {
            Title = "遗忘古林的最后一页手记",
            Body = "# 致莱拉的未寄出信札\n\n> 「当你循着溯光的金鸣抵达裂谷时，不必为我悲伤。十二钟楼之下的齿轮已经开始倒转，钟表匠并非纯粹的恶人——只是他愿意押上整个下界的明天。」\n\n- **真相一**：浮岛的浮空星脉正以百年未见的速度衰减。\n- **真相二**：无需重启旧帝国秩序，只要将七枚残片归于星潮共振点即可重续星辉。"
        });

        var c1 = new CharacterProfile
        {
            Id = "char_lyra", Name = "莱拉·星语", Title = "末代观星司", Alias = "银瞳抄录者",
            Gender = "女", Age = "21 岁",
            Race = raceStarborn.Title, RaceLoreId = raceStarborn.Id,
            Faction = facObservatory.Title, FactionLoreId = facObservatory.Id,
            Birthday = "霜降之月 17 日 · 织星座", ThemeColor = "#D9B66B",
            Appearance = "及腰的灰银长发以黄铜星环束起，右眼虹膜内浮动着微弱的金砂光晕；常披一件内衬绘满星轨暗纹的午夜蓝大氅。",
            Personality = "外冷内热、习惯用星象和逻辑掩饰焦虑，对古老典籍近乎偏执，但在同伴陷入迷茫时总能给出最温柔的指引。",
            Abilities = "擅长星轨编织与古星语铭文破译，实战中偏向战术辅助与阵法展开。",
            Background = "自幼在悬空岛上的银穹观星台长大。三年前「苍白星陨」之夜，她的导师奥利安在封存裂隙时失踪，仅留下一枚残缺的星盘核心。为寻回真相，莱拉离开高塔踏入下界，与凯伦、希尔薇并肩踏上寻星之途。",
            Quote = "群星从不撒谎，只是世人总在读错它们的句读。",
            ParentCharacterId = c5.Id,
            HierarchyRole = "观星台末代继承者 / 弟子",
            GraphX = 360, GraphY = 235
        };
        c1.Tags.Add("观星者"); c1.Tags.Add("克制温柔"); c1.Tags.Add("高塔出身");
        c1.CustomFields.Add(new CustomFieldItem { Label = "身高", Value = "166 cm" });
        c1.CustomFields.Add(new CustomFieldItem { Label = "偏爱", Value = "微苦的月桂红茶、雨夜的羊皮纸气息" });
        c1.LinkedSkills.Add(new CharacterCardLink { LoreId = skillWeave.Id, CustomNote = "熟练度：精通" });
        c1.LinkedItems.Add(new CharacterCardLink { LoreId = itemAstrolabe.Id, CustomNote = "随身贴身佩器" });
        c1.LinkedItems.Add(new CharacterCardLink { LoreId = itemCore.Id, CustomNote = "持有 1/7 残片" });
        c1.FreeDocSections.Add(new CharacterDocSection
        {
            Title = "角色印象与细节习惯",
            Body = "# 观星台之外的莱拉\n\n离开银穹高塔后，莱拉第一次接触到下界喧闹的云海集市。\n\n> 「原来下界的面包刚出炉时，竟然比古籍还烫手。」\n\n**日常小习惯**：\n- 紧张时会下意识摩挲袖口里的黄铜折叠星环。\n- 睡觉前一定要在笔记本上记下当日可见的星座方位，哪怕在雷暴夜也会画一个小小的问号。"
        });
        c1.FreeDocSections.Add(new CharacterDocSection
        {
            Title = "成长弧光与核心伏笔",
            Body = "## 从「记录命运」到「改写星轨」\n\n故事初期，她坚信星盘写就的命运不可违逆；但在遗忘古林读到导师留影、并在十二钟楼直面维斯珀的质问后，她终于领悟——星图从来不是囚笼，而是给旅人指路的灯火。"
        });

        var c2 = new CharacterProfile
        {
            Id = "char_kaelen", Name = "凯伦·灰烬", Title = "断誓灯塔守望者", Alias = "渡雾剑客",
            Gender = "男", Age = "25 岁",
            Race = raceHuman.Title, RaceLoreId = raceHuman.Id,
            Faction = facGuild.Title, FactionLoreId = facGuild.Id,
            Birthday = "烬火之月 4 日 · 孤狼座", ThemeColor = "#6E8EFB",
            Appearance = "微卷深黑短发，左颊有一道星蚀留下的淡青细痕；穿着磨损的深蓝航海皮甲，腰间悬着一柄缠满符布的重剑。",
            Personality = "散漫毒舌、重诺守信，口头上总说“给钱才办事”，实际上却一次次替素不相识的流民挡下灾厄。",
            Abilities = "旧帝国王牌近战剑术，辅以压制星蚀反噬的禁技「熄星斩」。",
            Background = "曾是帝国星舰护卫队副官，星历 294 年雾港撤离事件中违抗军令掩护平民撤离遭革职。如今在北境断誓灯塔以护航谋生，接下莱拉的委托后重返雾港直面旧日阴影。",
            Quote = "别拿命运吓唬我，我连欠条都还没还清呢。",
            HierarchyRole = "无归航盟资深护航员",
            GraphX = 685, GraphY = 235
        };
        c2.Tags.Add("嘴硬心软"); c2.Tags.Add("前任军官"); c2.Tags.Add("星蚀者");
        c2.CustomFields.Add(new CustomFieldItem { Label = "身高", Value = "183 cm" });
        c2.CustomFields.Add(new CustomFieldItem { Label = "弱点", Value = "极度不擅长应对小孩子哭泣" });
        c2.LinkedSkills.Add(new CharacterCardLink { LoreId = skillExtinguish.Id, CustomNote = "左臂星蚀限制：每日最多 1 次" });
        c2.LinkedItems.Add(new CharacterCardLink { LoreId = itemSword.Id, CustomNote = "主战武器" });
        c2.FreeDocSections.Add(new CharacterDocSection
        {
            Title = "断誓灯塔的守夜记录",
            Body = "## 为什么还留着那盏坏掉的航灯？\n\n> 「总要有人在起雾的时候把灯点着，哪怕只是给迷路的邮差看一眼。」\n\n灯塔抽屉里至今压着当年雾港获救流民留下的三十七张手写字条，凯伦从未向任何人提过。"
        });

        var c3 = new CharacterProfile
        {
            Id = "char_vesper", Name = "维斯珀·绯夜", Title = "炼星工坊首席", Alias = "钟表匠",
            Gender = "未知 / 中性", Age = "外表 28 岁",
            Race = raceAutomaton.Title, RaceLoreId = raceAutomaton.Id,
            Faction = facCouncil.Title, FactionLoreId = facCouncil.Id,
            Birthday = "铸造日 · 秘仪之月 29 日", ThemeColor = "#F06A7B",
            Appearance = "酒红色长发编成松散麻花辫，佩戴单边齿轮单片镜；指节呈细腻陶瓷质感，透出微弱赤金辉光。",
            Personality = "优雅戏谑、对“灵魂的重量”充满好奇，既可以是慷慨的资助者，也可能是推波助澜的棋手。",
            Abilities = "精通古代炼金重构术与星核精密修补，掌握十二钟楼地下自律机关守卫。",
            Background = "诞生于旧纪元末期的自律造物，亲眼见证了星穹崩裂。曾与大导师奥利安共研星盘，但因理念决裂而分道扬镳；如今坐镇雾港十二钟楼，暗中推动「逆轨计划」。",
            Quote = "倘若神明打碎了怀表，那就由工匠来重新上弦吧。",
            HierarchyRole = "赤铜议会首席工匠",
            GraphX = 525, GraphY = 445
        };
        c3.Tags.Add("神秘幕后"); c3.Tags.Add("炼金工匠"); c3.Tags.Add("优雅危险");
        c3.CustomFields.Add(new CustomFieldItem { Label = "驱动核心", Value = "初代赤金星核（残存 62%）" });
        c3.LinkedSkills.Add(new CharacterCardLink { LoreId = skillRebuild.Id, CustomNote = "宗师级" });
        c3.LinkedItems.Add(new CharacterCardLink { LoreId = itemCore.Id, CustomNote = "暗中已收集 2 枚残片" });
        c3.FreeDocSections.Add(new CharacterDocSection
        {
            Title = "十二钟楼的秘密实验录",
            Body = "## 逆轨计划：残酷还是仁慈？\n\n维斯珀精确测算出云海浮岛将在百年内陆续坠入无底云渊。在钟表匠的逻辑里，牺牲部分边陲浮岛的星脉以强行重启初代星盘，是唯一“可计算的救赎”。"
        });

        var c4 = new CharacterProfile
        {
            Id = "char_sylvie", Name = "希尔薇", Title = "云海邮差", Alias = "风铃雀",
            Gender = "女", Age = "16 岁",
            Race = raceWinged.Title, RaceLoreId = raceWinged.Id,
            Faction = facGuild.Title, FactionLoreId = facGuild.Id,
            Birthday = "初风之月 9 日 · 飞燕座", ThemeColor = "#5EEAD4",
            Appearance = "浅碧短发翘起几缕呆毛，耳侧生有淡金羽饰；背着塞满信件与星图卷轴的皮革邮包。",
            Personality = "元气机敏、八卦雷达全开，是整片云海最靠谱的情报传递者。",
            Abilities = "天生气流聆听与微型风帆艇「白羽三号」特技驾驶。",
            Background = "在无归航盟自由港长大的孤儿，视凯伦为亦兄亦父的靠山，也是把莱拉和凯伦凑成搭档的“始作俑者”。在十二钟楼雾夜潜入战中，凭一己之力驾艇接应全员突围。",
            Quote = "只要邮费给够，连失落的浮空岛我都能送到！",
            ParentCharacterId = c2.Id,
            HierarchyRole = "护航搭档 / 义妹",
            GraphX = 205, GraphY = 395
        };
        c4.Tags.Add("元气少女"); c4.Tags.Add("情报通"); c4.Tags.Add("航海搭档");
        c4.CustomFields.Add(new CustomFieldItem { Label = "身高", Value = "155 cm" });
        c4.CustomFields.Add(new CustomFieldItem { Label = "座驾", Value = "微型风帆艇「白羽三号」" });
        c4.LinkedSkills.Add(new CharacterCardLink { LoreId = skillWindWhisper.Id, CustomNote = "天生满级直觉" });
        c4.LinkedItems.Add(new CharacterCardLink { LoreId = itemSkiff.Id, CustomNote = "贴身爱艇" });

        // ==================== 4. ASSEMBLE WORLD & RELATIONSHIPS ====================
        var world = new WorldProject
        {
            Id = "sample_astral_codex",
            Name = "星海遗典 · 示例世界",
            Tagline = "当群星坠入云海，遗忘之史便开始低语",
            Genre = "星辰幻想 / 蒸汽炼金 / 群像冒险",
            AccentColor = "#D9B66B",
            ActiveCalendarId = calStar.Id,
            Description = "在遥远的「星陨之夜」后，大地崩裂为漂浮于无尽云海之上的千百浮空群岛。维系世界重力的古代星盘碎裂四散，唯有依托「星辉共鸣」与云海飞艇，各个城邦才得以在漂移的星轨间延续文明。\n\n本示例已完整串联「角色档案 · 动态关系网 & 势力层级树 · 七大分类设定集 · 多历法与 IF 分支时间轴 · 多层级手绘舆图与生态联动」，你可以直接探索或以此为灵感开启自己的世界观！",
            RulesNote = "1. 星辉能源并非取之不尽，过度汲取会引发「星蚀」结晶化。\n2. 地图上的城邦、锚点、角色头像、历史事件火漆与势力疆域均已和设定集、角色卡、时间轴双向打通——可切到「🗺 手绘舆图工坊 → 🧭 探索模式」体验一键飞跃与双击下钻子地图！\n3. 你可以直接修改此示例，或点击右上角「＋ 新建世界观」开启原创项目。"
        };

        world.Calendars.Add(calStar);
        world.Calendars.Add(calEmpire);
        world.Calendars.Add(calGuild);

        world.Characters.Add(c1);
        world.Characters.Add(c2);
        world.Characters.Add(c3);
        world.Characters.Add(c4);
        world.Characters.Add(c5);

        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c5.Id, TargetCharacterId = c1.Id,
            Label = "授业师徒", Color = "#CBD5E1", IsBidirectional = true,
            Description = "奥利安抚养并教导莱拉成长，失踪前将最珍贵的「溯光」星象仪托付于她。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c5.Id, TargetCharacterId = c3.Id,
            Label = "旧盟决裂", Color = "#F59E0B", IsBidirectional = true, IsDashed = true,
            Description = "二人曾共同破译初代星盘图纸，最终因「是否以边陲浮岛为代价强行逆轨」彻底分道扬镳。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c1.Id, TargetCharacterId = c2.Id,
            Label = "雇佣与同行", Color = "#D9B66B", IsBidirectional = true,
            Description = "起初只是雇主与护卫的契约，但在穿越星陨裂谷与雾港围追后成为彼此最信赖的旅伴。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c2.Id, TargetCharacterId = c4.Id,
            Label = "兄妹般照拂", Color = "#5EEAD4", IsBidirectional = true,
            Description = "凯伦在风暴中救下年幼的希尔薇后一直照料她，而希尔薇则负责管束凯伦别乱花钱。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c1.Id, TargetCharacterId = c3.Id,
            Label = "亦敌亦友", Color = "#F06A7B", IsBidirectional = true, IsDashed = true,
            Description = "双方都在追寻残缺的星盘核心，理念针锋相对却又不得不数次共享古老情报。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c3.Id, TargetCharacterId = c2.Id,
            Label = "星蚀研究样本", Color = "#A78BFA", IsBidirectional = false, IsDashed = true,
            Description = "维斯珀对凯伦能够压制星蚀的体质抱有浓厚兴趣，曾暗中赠予他抑制剂。"
        });
        world.Relationships.Add(new CharacterRelationship
        {
            SourceCharacterId = c4.Id, TargetCharacterId = c1.Id,
            Label = "崇拜与憧憬", Color = "#6E8EFB", IsBidirectional = false,
            Description = "希尔薇非常喜欢听莱拉讲述银穹高塔里的星辰传说。"
        });

        // Add all 19 Lore entries covering ALL 7 categories
        foreach (var l in new[]
        {
            facObservatory, facGuild, facCouncil,
            geoObservatory, geoMistHarbor, geoSailPier, geoLighthouse, geoSunkenAbyss,
            raceStarborn, raceHuman, raceAutomaton, raceWinged,
            skillWeave, skillExtinguish, skillRebuild, skillWindWhisper,
            itemAstrolabe, itemSword, itemCore, itemSkiff,
            loreResonance, loreCulture
        })
        {
            world.LoreEntries.Add(l);
        }

        // ==================== 5. CHRONICLE ERAS, MAINLINE CONTINUATION & IF BRANCH ====================
        var era1 = new TimelineEra { Id = "era_fall", Name = "星陨纪", SpanLabel = "星历 0 — 299 年", Color = "#6E8EFB", Order = 1 };
        var era2 = new TimelineEra { Id = "era_silver", Name = "银穹新历", SpanLabel = "星历 300 年 — 至今", Color = "#D9B66B", Order = 2 };
        world.Eras.Add(era1);
        world.Eras.Add(era2);

        var ev1 = new TimelineEvent
        {
            Id = "ev_01", EraId = era1.Id, BranchId = "main", BaseYear = 0, SubDateLabel = "极夜",
            DateLabel = "星历 0 年 · 极夜", Title = "天穹崩裂与浮岛纪元开启",
            Importance = "关键转折", Color = "#6E8EFB", Order = 1,
            Summary = "初代星盘过载碎裂，古老大陆分崩离析并升入无尽云海。",
            Details = "伴随长达七日的极夜流星雨，旧帝国首都沉入云渊。幸存的观星者依托残余星盘在天极之巅建立了最早的浮空避难所。"
        };
        ev1.CalendarOverrides[calEmpire.Id] = "旧帝国末元 · 崩穹之夜";
        ev1.LinkedLoreIds.Add(itemCore.Id);
        ev1.LinkedLoreIds.Add(geoSunkenAbyss.Id);

        var ev2 = new TimelineEvent
        {
            Id = "ev_02", EraId = era1.Id, BranchId = "main", BaseYear = 294, SubDateLabel = "霜月",
            DateLabel = "星历 294 年 · 霜月", Title = "雾港撤离事件",
            Importance = "重大事件", Color = "#5EEAD4", Order = 2,
            Summary = "凯伦违抗封锁命令掩护流民飞艇脱险，自此离开帝国军籍。",
            Details = "星蚀潮汐突袭西境雾港，凯伦率护卫小队死守撤离栈桥三小时，救出数百流民，左臂也在该役首次染上星蚀。"
        };
        ev2.LinkedCharacterIds.Add(c2.Id);
        ev2.LinkedLoreIds.Add(loreResonance.Id);
        ev2.LinkedLoreIds.Add(geoMistHarbor.Id);

        var ev3 = new TimelineEvent
        {
            Id = "ev_03", EraId = era2.Id, BranchId = "main", BaseYear = 301, SubDateLabel = "苍白星陨之夜",
            DateLabel = "星历 301 年 · 苍白星陨之夜", Title = "观星台裂隙与导师失踪",
            Importance = "关键转折", Color = "#D9B66B", Order = 3,
            Summary = "天极域再现星轨逆行，大导师奥利安孤身封锁圣堂后下落不明。",
            Details = "当夜整座银穹观星台的浑天仪同时倒转。莱拉在空无一人的星象殿中拾得残缺的星盘核心与折叠星象仪「溯光」。"
        };
        ev3.LinkedCharacterIds.Add(c1.Id);
        ev3.LinkedCharacterIds.Add(c5.Id);
        ev3.LinkedLoreIds.Add(facObservatory.Id);
        ev3.LinkedLoreIds.Add(geoObservatory.Id);
        ev3.LinkedLoreIds.Add(itemAstrolabe.Id);

        var ev4 = new TimelineEvent
        {
            Id = "ev_04", EraId = era2.Id, BranchId = "main", BaseYear = 304, SubDateLabel = "初风之月",
            DateLabel = "星历 304 年 · 初风之月", Title = "断誓灯塔的深夜委托",
            Importance = "重大事件", Color = "#F06A7B", Order = 4,
            Summary = "在希尔薇的牵线下，莱拉推开了凯伦灯塔的大门，寻星之旅启航。",
            Details = "面对悬赏高昂却前途未卜的「寻星航行」，凯伦最终点亮了北境断誓灯塔航标；而在西境雾港深处，维斯珀也拨动了赤铜怀表指针。"
        };
        ev4.LinkedCharacterIds.Add(c1.Id); ev4.LinkedCharacterIds.Add(c2.Id);
        ev4.LinkedCharacterIds.Add(c3.Id); ev4.LinkedCharacterIds.Add(c4.Id);
        ev4.LinkedLoreIds.Add(facGuild.Id);
        ev4.LinkedLoreIds.Add(geoLighthouse.Id);

        // Story Continuation Events!
        var ev5 = new TimelineEvent
        {
            Id = "ev_05", EraId = era2.Id, BranchId = "main", BaseYear = 304, SubDateLabel = "霜降之月",
            DateLabel = "星历 304 年 · 霜降之月", Title = "遗忘古林的星盘共鸣",
            Importance = "关键转折", Color = "#A78BFA", Order = 5,
            Summary = "主角团深入星陨裂谷，借「星轨编织」重现导师奥利安的留影与逆轨真相。",
            Details = "恰逢星潮放灯节前夜，莱拉的「溯光」在遗忘古林剧烈金鸣。她耗尽精神力展开星轨编织，首次亲眼见到三年前奥利安在此留下的记忆残影，揭开赤铜议会「逆轨计划」的惊人内幕，凯伦则以一记「熄星斩」护住众人突出星蚀晶兽重围。"
        };
        ev5.LinkedCharacterIds.Add(c1.Id); ev5.LinkedCharacterIds.Add(c2.Id);
        ev5.LinkedCharacterIds.Add(c4.Id); ev5.LinkedCharacterIds.Add(c5.Id);
        ev5.LinkedLoreIds.Add(geoSunkenAbyss.Id);
        ev5.LinkedLoreIds.Add(skillWeave.Id);
        ev5.LinkedLoreIds.Add(skillExtinguish.Id);

        var ev6 = new TimelineEvent
        {
            Id = "ev_06", EraId = era2.Id, BranchId = "main", BaseYear = 305, SubDateLabel = "凛冬初雪",
            DateLabel = "星历 305 年 · 凛冬初雪", Title = "十二钟楼的雾夜对峙",
            Importance = "关键转折", Color = "#F59E0B", Order = 6,
            Summary = "莱拉一行潜入雾港地下十二钟楼，与钟表匠维斯珀正面对决并夺回星图密钥。",
            Details = "在轰鸣的赤铜齿轮之间，维斯珀向莱拉展示了浮岛星脉枯竭的残酷观测数据，抛出「重启旧穹还是共寻新轨」的终极抉择。最终希尔薇驾驶「白羽三号」冲破海雾闸门，载着全员与夺回的第二枚星盘坐标驶向东境风帆栈桥。"
        };
        ev6.CalendarOverrides[calGuild.Id] = "航历 125 年 · 破雾突围夜";
        ev6.LinkedCharacterIds.Add(c1.Id); ev6.LinkedCharacterIds.Add(c2.Id);
        ev6.LinkedCharacterIds.Add(c3.Id); ev6.LinkedCharacterIds.Add(c4.Id);
        ev6.LinkedLoreIds.Add(geoMistHarbor.Id);
        ev6.LinkedLoreIds.Add(facCouncil.Id);
        ev6.LinkedLoreIds.Add(itemSkiff.Id);

        // Parallel IF Branch forked from ev3!
        var ifBranch = new TimelineBranch
        {
            Id = "branch_if_mentor",
            Name = "IF · 若导师封存失败、莱拉携星盘叛逃",
            ParentBranchId = "main",
            ForkFromEventId = ev3.Id,
            Color = "#F472B6",
            Description = "平行世界线：如果苍白星陨之夜圣堂失守，莱拉被迫与赤铜议会合作……"
        };
        world.TimelineBranches.Add(ifBranch);

        var evIf1 = new TimelineEvent
        {
            Id = "ev_if_01", EraId = era2.Id, BranchId = ifBranch.Id, BaseYear = 302, SubDateLabel = "残星之月",
            DateLabel = "星历 302 年 · 残星之月", Title = "银穹坠落与赤铜契约",
            Importance = "关键转折", Color = "#F472B6", Order = 7,
            Summary = "高塔被星蚀吞没，莱拉为保全星盘核心与钟表匠维斯珀签下危险契约。",
            Details = "在这条 IF 线中，莱拉从未前往断誓灯塔，而是成为了雾港赤铜议会最年轻的暗影观星顾问。"
        };
        evIf1.LinkedCharacterIds.Add(c1.Id);
        evIf1.LinkedCharacterIds.Add(c3.Id);
        evIf1.LinkedLoreIds.Add(geoObservatory.Id);

        var evIf2 = new TimelineEvent
        {
            Id = "ev_if_02", EraId = era2.Id, BranchId = ifBranch.Id, BaseYear = 305, SubDateLabel = "霜降之月",
            DateLabel = "星历 305 年 · 霜降之月", Title = "风帆栈桥宿敌重逢",
            Importance = "重大事件", Color = "#A78BFA", Order = 8,
            Summary = "率领炼金舰队的莱拉与守护自由港的凯伦在放灯夜风暴中兵戎相见。",
            Details = "原本最默契的旅伴，在这条世界线里站在了命运天平的两端。"
        };
        evIf2.LinkedCharacterIds.Add(c1.Id);
        evIf2.LinkedCharacterIds.Add(c2.Id);
        evIf2.LinkedLoreIds.Add(geoSailPier.Id);
        evIf2.LinkedLoreIds.Add(loreCulture.Id);

        foreach (var e in new[] { ev1, ev2, ev3, ev4, ev5, ev6, evIf1, evIf2 })
            world.TimelineEvents.Add(e);

        // ==================== 6. THREE MULTI-LEVEL HAND-DRAWN MAPS + FULL ECOSYSTEM LINKING ====================
        // Map 1: Main Continent Atlas (Seed 20261216 — verified museum-grade coastline, mountains, dense forests, lake, rivers, bridges!)
        var mainMap = new ParchmentMap
        {
            Id = "map_sample_parchment",
            Name = "星海古陆 · 舆图全卷",
            StyleId = MapStylePack.MedievalParchmentInk.Id,
            CartoucheTitle = "星海遗典古陆图",
            CartoucheSubtitle = "ASTRAL CODEX ATLAS",
            BiomeDensity = "Classic",
            Seed = 20261216,
            ShowTerritories = true
        };
        ParchmentMapEngine.GenerateFantasyMap(mainMap, "Continent", mainMap.Seed, populateFeatures: true);

        // Map 2: Drill-Down Sub-Map — Mist Harbor (雾港 · 十二钟楼区域详图)
        var subMistMap = new ParchmentMap
        {
            Id = "map_sub_mistharbor",
            Name = "雾港 · 十二钟楼详图",
            ParentMapId = mainMap.Id,
            StyleId = MapStylePack.MedievalParchmentInk.Id,
            CartoucheTitle = "雾港峡湾详图",
            CartoucheSubtitle = "MIST HARBOR SECTOR",
            BiomeDensity = "Classic",
            Seed = 20261299,
            ShowTerritories = true
        };
        ParchmentMapEngine.GenerateFantasyMap(subMistMap, "FjordPeninsula", subMistMap.Seed, populateFeatures: true);

        // Map 3: Drill-Down Sub-Map — Silver Observatory Isle (天极浮岛 · 银穹高塔详图)
        var subObsMap = new ParchmentMap
        {
            Id = "map_sub_observatory",
            Name = "天极浮岛 · 银穹高塔详图",
            ParentMapId = mainMap.Id,
            StyleId = MapStylePack.MedievalParchmentInk.Id,
            CartoucheTitle = "天极银穹域详图",
            CartoucheSubtitle = "SILVER OBSERVATORY",
            BiomeDensity = "Classic",
            Seed = 20261288,
            ShowTerritories = true
        };
        ParchmentMapEngine.GenerateFantasyMap(subObsMap, "Archipelago", subObsMap.Seed, populateFeatures: true);

        // Locate real generated landmarks on Main Map & rename + wire EVERY ecosystem link!
        var citadel = mainMap.Stamps.FirstOrDefault(s => s.Kind == "castle_citadel");
        var portHarbor = mainMap.Stamps.FirstOrDefault(s => s.Kind == "port_harbor");
        var walledCity = mainMap.Stamps.FirstOrDefault(s => s.Kind == "walled_city");
        var lighthouse = mainMap.Stamps.FirstOrDefault(s => s.Kind is "port_lighthouse" or "watchtower");
        var ruins = mainMap.Stamps.FirstOrDefault(s => s.Kind == "ruins");

        // Align nearby generated calligraphic labels to authentic story place names!
        RenameNearestLabel(mainMap, citadel, "天极银穹高塔", geoObservatory.Id, subObsMap.Id, "银穹观星台总部所在地 · 双击下钻高塔区域详图");
        RenameNearestLabel(mainMap, portHarbor, "雾港·十二钟楼", geoMistHarbor.Id, subMistMap.Id, "赤铜议会腹地 · 双击下钻雾港峡湾详图");
        RenameNearestLabel(mainMap, walledCity, "风帆栈桥", geoSailPier.Id, "", "无归航盟自由港 · 每年星潮放灯节主会场");
        var seaLbl = mainMap.Labels.FirstOrDefault(l => l.Preset == "Ocean");
        if (seaLbl is not null)
        {
            seaLbl.Text = "无 尽 云 海";
            seaLbl.LinkedLoreId = loreCulture.Id;
            seaLbl.LocationNote = "群岛漂浮其上的广袤云海，星潮放灯节的星灯将随上升气流飘过此海。";
        }

        // Bind Main Map Landmarks (Stamps)
        if (citadel is not null)
        {
            citadel.DisplayName = "天极银穹高塔";
            citadel.LinkedLoreId = geoObservatory.Id;
            citadel.LinkedChildMapId = subObsMap.Id;
            citadel.LocationNote = "观星司圣堂，莱拉与大导师奥利安的故乡；双击可下钻进入天极浮岛区域详图。";

            BindCharacterLocation(c1, mainMap, citadel.Id, "天极银穹高塔", isHome: true, isResidence: true);
            BindCharacterLocation(c5, mainMap, citadel.Id, "天极银穹高塔", isHome: true, isResidence: false);
            BindEventLocation(ev3, mainMap, citadel.Id, "天极银穹高塔");
            BindEventLocation(evIf1, mainMap, citadel.Id, "天极银穹高塔");

            mainMap.Territories.Add(CreateOrganicTerritory(
                "银穹观星台领地", facObservatory.Id, "#8A6228", citadel.X, citadel.Y, rx: 195, ry: 145,
                note: "由银穹观星台管辖的中央高地圣域，实行「银穹星历」。"));
        }

        if (portHarbor is not null)
        {
            portHarbor.DisplayName = "雾港 · 十二钟楼";
            portHarbor.LinkedLoreId = geoMistHarbor.Id;
            portHarbor.LinkedChildMapId = subMistMap.Id;
            portHarbor.LocationNote = "赤铜议会炼金大港与地下十二钟楼所在地；双击可下钻进入雾港区域详图。";

            BindCharacterLocation(c3, mainMap, portHarbor.Id, "雾港 · 十二钟楼", isHome: true, isResidence: true);
            BindCharacterLocation(c2, mainMap, portHarbor.Id, "雾港 · 十二钟楼", isHome: true, isResidence: false);
            BindEventLocation(ev2, mainMap, portHarbor.Id, "雾港 · 十二钟楼");
            BindEventLocation(ev6, mainMap, portHarbor.Id, "雾港 · 十二钟楼");

            mainMap.Territories.Add(CreateOrganicTerritory(
                "赤铜议会雾港势力圈", facCouncil.Id, "#7C3A2D", portHarbor.X - 15, portHarbor.Y + 10, rx: 180, ry: 155,
                note: "赤铜议会实际掌控的西境峡湾与工业矿区，沿用「旧帝国皇历」。"));
        }

        if (walledCity is not null)
        {
            walledCity.DisplayName = "自由港 · 风帆栈桥";
            walledCity.LinkedLoreId = geoSailPier.Id;
            walledCity.LocationNote = "无归航盟总部与云海邮局所在地，希尔薇的故乡与常驻港。";

            BindCharacterLocation(c4, mainMap, walledCity.Id, "自由港 · 风帆栈桥", isHome: true, isResidence: true);
            BindEventLocation(evIf2, mainMap, walledCity.Id, "自由港 · 风帆栈桥");

            mainMap.Territories.Add(CreateOrganicTerritory(
                "无归航盟自由海域", facGuild.Id, "#35566B", walledCity.X + 10, walledCity.Y - 15, rx: 185, ry: 165,
                note: "东境自由商港与周边航路保护区，通行「自由航盟历」。"));
        }

        if (lighthouse is not null)
        {
            lighthouse.DisplayName = "断誓灯塔";
            lighthouse.LinkedLoreId = geoLighthouse.Id;
            lighthouse.LocationNote = "凯伦·灰烬的北境守望居所，也是星历 304 年寻星之旅的真正起点。";

            BindCharacterLocation(c2, mainMap, lighthouse.Id, "断誓灯塔", isHome: false, isResidence: true);
            BindEventLocation(ev4, mainMap, lighthouse.Id, "断誓灯塔");
        }

        if (ruins is not null)
        {
            ruins.DisplayName = "旧帝国沉星遗迹";
            ruins.LinkedLoreId = geoSunkenAbyss.Id;
            ruins.LocationNote = "初代星盘坠落留下的古帝国断壁残垣。";
            BindEventLocation(ev1, mainMap, ruins.Id, "旧帝国沉星遗迹");
        }

        // 2 Lightweight Invisible-on-Export Location Anchors on Main Map!
        double anchorX = ruins is not null ? ruins.X - 42 : 570;
        double anchorY = ruins is not null ? ruins.Y + 34 : 355;
        var anchorWoods = new MapAnchorItem
        {
            Id = "anchor_sunken_woods",
            Name = "星陨裂谷 · 遗忘古林",
            X = Math.Clamp(anchorX, 180, 1400),
            Y = Math.Clamp(anchorY, 150, 840),
            IconKind = "Secret",
            LinkedLoreId = geoSunkenAbyss.Id,
            LocationNote = "莱拉在此用「溯光」重现了导师奥利安留下的记忆残影（此为隐形地点锚点，导出成品时自动隐藏）。"
        };
        mainMap.Anchors.Add(anchorWoods);
        BindCharacterLocation(c5, mainMap, anchorWoods.Id, anchorWoods.Name, isHome: false, isResidence: true);
        BindEventLocation(ev5, mainMap, anchorWoods.Id, anchorWoods.Name);

        var anchorFestival = new MapAnchorItem
        {
            Id = "anchor_lantern_current",
            Name = "星潮放灯航眼",
            X = 1140,
            Y = 760,
            IconKind = "Region",
            LinkedLoreId = loreCulture.Id,
            LocationNote = "每年霜降之月放飞的黄铜星灯都会借由这股温暖上升云潮飘向天穹。"
        };
        mainMap.Anchors.Add(anchorFestival);

        // Wire landmarks inside Sub-Map 2 (雾港 · 十二钟楼详图)
        var subMistPort = subMistMap.Stamps.FirstOrDefault(s => s.Kind is "port_harbor" or "castle_citadel" or "walled_city");
        if (subMistPort is not null)
        {
            subMistPort.DisplayName = "十二钟楼地下工坊入口";
            subMistPort.LinkedLoreId = geoMistHarbor.Id;
            subMistPort.LocationNote = "维斯珀·绯夜的炼星核心工坊所在，正下方即十二座巨型赤铜齿轮塔。";
            RenameNearestLabel(subMistMap, subMistPort, "十二钟楼工坊", geoMistHarbor.Id, "", "赤铜议会秘密核心区");
        }
        subMistMap.Anchors.Add(new MapAnchorItem
        {
            Id = "anchor_mist_escape",
            Name = "雾港撤离旧栈道",
            X = 640,
            Y = 560,
            IconKind = "Star",
            LinkedLoreId = geoMistHarbor.Id,
            LocationNote = "星历 294 年凯伦率小队死守三小时、掩护流民飞艇突围的历史旧址。"
        });

        // Wire landmarks inside Sub-Map 3 (天极浮岛 · 银穹高塔详图)
        var subObsCitadel = subObsMap.Stamps.FirstOrDefault(s => s.Kind is "castle_citadel" or "walled_city");
        if (subObsCitadel is not null)
        {
            subObsCitadel.DisplayName = "三环浑天仪圣堂";
            subObsCitadel.LinkedLoreId = geoObservatory.Id;
            subObsCitadel.LocationNote = "观星台最高殿堂，苍白星陨之夜三座浑天仪曾在此同时逆转。";
            RenameNearestLabel(subObsMap, subObsCitadel, "银穹观星圣堂", geoObservatory.Id, "", "银穹观星台最高圣殿");
        }
        subObsMap.Anchors.Add(new MapAnchorItem
        {
            Id = "anchor_obs_vault",
            Name = "银穹地底禁书库",
            X = 820,
            Y = 470,
            IconKind = "Secret",
            LinkedLoreId = itemCore.Id,
            LocationNote = "曾封存初代星盘残片与旧纪元禁史卷轴的密室。"
        });

        world.Maps.Add(mainMap);
        world.Maps.Add(subMistMap);
        world.Maps.Add(subObsMap);

        return world;
    }

    private static void RenameNearestLabel(
        ParchmentMap map, MapStampItem? nearStamp, string newText,
        string linkedLoreId, string linkedChildMapId, string note)
    {
        if (nearStamp is null || map.Labels.Count == 0) return;
        var nearest = map.Labels
            .Where(l => l.Preset != "Ocean")
            .OrderBy(l => Math.Pow(l.X - nearStamp.X, 2) + Math.Pow(l.Y - nearStamp.Y, 2))
            .FirstOrDefault();
        if (nearest is null) return;
        double d = Math.Sqrt(Math.Pow(nearest.X - nearStamp.X, 2) + Math.Pow(nearest.Y - nearStamp.Y, 2));
        if (d > 140) return;

        nearest.Text = newText;
        nearest.LinkedLoreId = linkedLoreId;
        nearest.LinkedChildMapId = linkedChildMapId;
        nearest.LocationNote = note;
    }

    private static void BindCharacterLocation(
        CharacterProfile ch, ParchmentMap map, string elemId, string elemName, bool isHome, bool isResidence)
    {
        string display = $"{map.Name} · {elemName}";
        if (isHome)
        {
            ch.HomeMapId = map.Id;
            ch.HomeLocationId = elemId;
            ch.HomeLocationName = display;
        }
        if (isResidence)
        {
            ch.ResidenceMapId = map.Id;
            ch.ResidenceLocationId = elemId;
            ch.ResidenceLocationName = display;
        }
    }

    private static void BindEventLocation(TimelineEvent ev, ParchmentMap map, string elemId, string elemName)
    {
        ev.MapId = map.Id;
        ev.MapLocationId = elemId;
        ev.MapLocationName = $"{map.Name} · {elemName}";
    }

    private static MapTerritoryItem CreateOrganicTerritory(
        string name, string factionLoreId, string hex, double cx, double cy, double rx, double ry, string note)
    {
        var pts = new List<MapPoint>(8);
        double[] radFactors = [1.04, 0.92, 1.08, 0.95, 1.02, 0.88, 1.06, 0.96];
        for (int i = 0; i < radFactors.Length; i++)
        {
            double a = i * (Math.PI * 2.0 / radFactors.Length) - 0.35;
            double x = Math.Clamp(cx + Math.Cos(a) * rx * radFactors[i], 52, ParchmentMap.LogicalWidth - 52);
            double y = Math.Clamp(cy + Math.Sin(a) * ry * radFactors[i], 52, ParchmentMap.LogicalHeight - 52);
            pts.Add(new MapPoint(x, y));
        }

        return new MapTerritoryItem
        {
            Name = name,
            LinkedFactionLoreId = factionLoreId,
            BorderColorHex = hex,
            FillOpacity = 0.09,
            IsClosed = true,
            Note = note,
            Points = pts
        };
    }
}

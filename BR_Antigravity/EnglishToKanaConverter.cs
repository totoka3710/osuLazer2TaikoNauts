using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace BeatmapRespacer;

/// <summary>
/// 英語・ローマ字・アルファベット略語を発音ベースのひらがな読みに変換します。
/// 「英語も五十音」ソート用（例: "INTERNET YAMERO" -> "いんたーねっと やめろ"）。
/// </summary>
internal static class EnglishToKanaConverter
{
    private static readonly Regex WordOrSegmentRegex = new(
        @"[A-Za-zÀ-ÖØ-öø-ÿ][A-Za-zÀ-ÖØ-öø-ÿ0-9']*",
        RegexOptions.Compiled);

    private static readonly Regex CamelSplitRegex = new(
        @"(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])",
        RegexOptions.Compiled);

    // アルファベット単文字の一般的なカタカナ/ひらがな読み（例: T氏 -> てぃーし）
    private static readonly Dictionary<char, string> SingleLetterReading = new()
    {
        ['a'] = "えー", ['b'] = "びー", ['c'] = "しー", ['d'] = "でぃー", ['e'] = "いー",
        ['f'] = "えふ", ['g'] = "じー", ['h'] = "えいち", ['i'] = "あい", ['j'] = "じぇー",
        ['k'] = "けー", ['l'] = "える", ['m'] = "えむ", ['n'] = "えぬ", ['o'] = "おー",
        ['p'] = "ぴー", ['q'] = "きゅー", ['r'] = "あーる", ['s'] = "えす", ['t'] = "てぃー",
        ['u'] = "ゆー", ['v'] = "ぶい", ['w'] = "だぶりゅー", ['x'] = "えっくす", ['y'] = "わい",
        ['z'] = "ぜっと"
    };

    // 頻出英単語・曲名・音楽用語・略語のカタカナ発音辞書（ひらがな表記）
    private static readonly Dictionary<string, string> WordDict = new(StringComparer.OrdinalIgnoreCase)
    {
        // 基本語・冠詞・前置詞・代名詞・助動詞
        ["a"] = "あ", ["an"] = "あん", ["the"] = "ざ", ["of"] = "おぶ", ["to"] = "とぅ",
        ["in"] = "いん", ["on"] = "おん", ["at"] = "あっと", ["for"] = "ふぉー", ["from"] = "ふろむ",
        ["with"] = "うぃず", ["without"] = "うぃずあうと", ["by"] = "ばい", ["as"] = "あず",
        ["and"] = "あんど", ["or"] = "おあ", ["but"] = "ばっと", ["if"] = "いふ", ["so"] = "そー",
        ["into"] = "いんとぅ", ["onto"] = "おんとぅ", ["out"] = "あうと", ["up"] = "あっぷ",
        ["down"] = "だうん", ["off"] = "おふ", ["over"] = "おーばー", ["under"] = "あんだー",
        ["about"] = "あばうと", ["after"] = "あふたー", ["before"] = "びふぉー", ["through"] = "するー",
        ["i"] = "あい", ["my"] = "まい", ["me"] = "みー", ["mine"] = "まいん",
        ["you"] = "ゆー", ["your"] = "ゆあ", ["yours"] = "ゆあーず", ["we"] = "うぃー", ["our"] = "あわー",
        ["us"] = "あす", ["he"] = "ひー", ["his"] = "ひず", ["him"] = "ひむ",
        ["she"] = "しー", ["her"] = "はー", ["it"] = "いっと", ["its"] = "いっつ",
        ["they"] = "ぜい", ["their"] = "ぜあ", ["them"] = "ぜむ",
        ["this"] = "でぃす", ["that"] = "ざっと", ["these"] = "じーず", ["those"] = "ぞーず",
        ["what"] = "ほわっと", ["who"] = "ふー", ["where"] = "うぇあ", ["when"] = "うぇん",
        ["why"] = "ほわい", ["how"] = "はう", ["which"] = "うぃっち",
        ["is"] = "いず", ["am"] = "あむ", ["are"] = "あー", ["was"] = "わず", ["were"] = "わー",
        ["be"] = "びー", ["been"] = "びーん", ["being"] = "びーいんぐ",
        ["do"] = "どぅ", ["does"] = "だず", ["did"] = "でぃど", ["done"] = "だん",
        ["have"] = "はぶ", ["has"] = "はず", ["had"] = "はど",
        ["can"] = "きゃん", ["could"] = "くっど", ["will"] = "うぃる", ["would"] = "うっど",
        ["shall"] = "しゃる", ["should"] = "しゅっど", ["may"] = "めい", ["might"] = "まいと",
        ["must"] = "ますと", ["not"] = "のっと", ["no"] = "のー", ["yes"] = "いえす",
        ["all"] = "おーる", ["more"] = "もあ", ["most"] = "もーすと", ["only"] = "おんりー",
        ["just"] = "じゃすと", ["now"] = "なう", ["never"] = "ねばー", ["ever"] = "えばー",
        ["always"] = "おーるうぇいず", ["forever"] = "ふぉーえばー", ["again"] = "あげいん",
        ["here"] = "ひあ", ["there"] = "ぜあ", ["every"] = "えぶり", ["everything"] = "えぶりしんぐ",
        ["nothing"] = "なっしんぐ", ["something"] = "さむしんぐ", ["anything"] = "えにしんぐ",
        ["someone"] = "さむわん", ["anyone"] = "えにわん", ["everyone"] = "えぶりわん",
        ["don't"] = "どんと", ["can't"] = "きゃんと", ["won't"] = "うぉんと", ["i'm"] = "あいむ",
        ["you're"] = "ゆあ", ["it's"] = "いっつ", ["let's"] = "れっつ", ["that's"] = "ざっつ",

        // 数詞・序数・曜日・月
        ["zero"] = "ぜろ", ["one"] = "わん", ["two"] = "つー", ["three"] = "すりー",
        ["four"] = "ふぉー", ["five"] = "ふぁいぶ", ["six"] = "しっくす", ["seven"] = "せぶん",
        ["eight"] = "えいと", ["nine"] = "ないん", ["ten"] = "てん", ["eleven"] = "いれぶん",
        ["twelve"] = "とぅえるぶ", ["hundred"] = "はんどれっど", ["thousand"] = "さうざんど",
        ["million"] = "みりおん", ["billion"] = "びりおん",
        ["first"] = "ふぁーすと", ["second"] = "せかんど", ["third"] = "さーど",
        ["fourth"] = "ふぉーす", ["fifth"] = "ふぃふす", ["sixth"] = "しっくす",
        ["seventh"] = "せぶんす", ["eighth"] = "えいす", ["ninth"] = "ないんす", ["tenth"] = "てんす",
        ["sunday"] = "さんでー", ["monday"] = "まんでー", ["tuesday"] = "ちゅーずでー",
        ["wednesday"] = "うぇんずでー", ["thursday"] = "さーずでー", ["friday"] = "ふらいでー",
        ["saturday"] = "さたでー", ["dec"] = "でっく", ["december"] = "でぃせんばー",

        // 頻出曲名・音ゲー・ボカロ・アニメ語彙
        ["internet"] = "いんたーねっと", ["angel"] = "えんじぇる", ["apple"] = "あっぷる",
        ["bad"] = "ばっど", ["good"] = "ぐっど", ["great"] = "ぐれーと", ["best"] = "べすと",
        ["blue"] = "ぶるー", ["red"] = "れっど", ["pink"] = "ぴんく", ["white"] = "ほわいと",
        ["black"] = "ぶらっく", ["green"] = "ぐりーん", ["yellow"] = "いえろー", ["purple"] = "ぱーぷる",
        ["orange"] = "おれんじ", ["gold"] = "ごーるど", ["golden"] = "ごーるでん", ["silver"] = "しるばー",
        ["crimson"] = "くりむぞん", ["scarlet"] = "すかーれっと", ["violet"] = "ばいおれっと",
        ["bird"] = "ばーど", ["cat"] = "きゃっと", ["dog"] = "どっぐ", ["fox"] = "ふぉっくす",
        ["wolf"] = "うるふ", ["dragon"] = "どらごん", ["phoenix"] = "ふぇにっくす", ["rabbit"] = "らびっと",
        ["bling"] = "ぶりんぐ", ["bang"] = "ばんぐ", ["born"] = "ぼーん", ["bounce"] = "ばうんす",
        ["calamity"] = "からみてぃ", ["fortune"] = "ふぉーちゅん", ["rage"] = "れいじ",
        ["crossing"] = "くろっしんぐ", ["cross"] = "くろす", ["field"] = "ふぃーるど",
        ["digital"] = "でじたる", ["life"] = "らいふ", ["live"] = "らいぶ", ["hacker"] = "はっかー",
        ["hack"] = "はっく", ["cyber"] = "さいばー", ["virtual"] = "ばーちゃる", ["system"] = "しすてむ",
        ["error"] = "えらー", ["code"] = "こーど", ["data"] = "でーた", ["pixel"] = "ぴくせる",
        ["ex"] = "えくす", ["re"] = "り", ["gotcha"] = "がっちゃ", ["make"] = "めいく",
        ["kick"] = "きっく", ["back"] = "ばっく", ["king"] = "きんぐ", ["queen"] = "くいーん",
        ["world"] = "わーるど", ["earth"] = "あーす", ["planet"] = "ぷらねっと", ["color"] = "からー",
        ["colour"] = "からー", ["next"] = "ねくすと", ["loli"] = "ろり", ["bomb"] = "ぼむ",
        ["mobius"] = "めびうす", ["moebius"] = "めびうす", ["lag"] = "らぐ", ["train"] = "とれいん",
        ["rocket"] = "ろけっと", ["pika"] = "ぴか", ["girl"] = "がーる", ["girls"] = "がーるず",
        ["boy"] = "ぼーい", ["boys"] = "ぼーいず", ["aquarium"] = "あくありうむ",
        ["end"] = "えんど", ["dream"] = "どりーむ", ["dreams"] = "どりーむず",
        ["remember"] = "りめんばー", ["reply"] = "りぷらい", ["haven"] = "へぶん", ["heaven"] = "へぶん",
        ["hell"] = "へる", ["signal"] = "しぐなる", ["stella"] = "すてら", ["rium"] = "りうむ",
        ["target"] = "たーげっと", ["love"] = "らぶ", ["lovely"] = "らぶりー", ["lover"] = "らばー",
        ["way"] = "うぇい", ["adventure"] = "あどべんちゃー", ["undead"] = "あんでっど",
        ["dead"] = "でっど", ["death"] = "です", ["die"] = "だい", ["alive"] = "あらいぶ",
        ["night"] = "ないと", ["knight"] = "ないと", ["light"] = "らいと", ["bright"] = "ぶらいと",
        ["dark"] = "だーく", ["darkness"] = "だーくねす", ["shadow"] = "しゃどう",
        ["star"] = "すたー", ["stars"] = "すたーず", ["starlight"] = "すたーらいと",
        ["moon"] = "むーん", ["moonlight"] = "むーんらいと", ["sun"] = "さん", ["sunshine"] = "さんしゃいん",
        ["sky"] = "すかい", ["fly"] = "ふらい", ["high"] = "はい", ["flight"] = "ふらいと",
        ["wing"] = "うぃんぐ", ["wings"] = "うぃんぐす", ["wind"] = "うぃんど", ["rain"] = "れいん",
        ["rainbow"] = "れいんぼー", ["snow"] = "すのー", ["ice"] = "あいす", ["fire"] = "ふぁいやー",
        ["flame"] = "ふれいむ", ["blaze"] = "ぶれいず", ["burn"] = "ばーん", ["burning"] = "ばーにんぐ",
        ["spark"] = "すぱーく", ["thunder"] = "さんだー", ["storm"] = "すとーむ", ["volt"] = "ぼると",
        ["tackle"] = "たっくる", ["voltage"] = "ぼるてーじ", ["electric"] = "えれくとりっく",
        ["heart"] = "はーと", ["soul"] = "そうる", ["mind"] = "まいんど", ["spirit"] = "すぴりっと",
        ["time"] = "たいむ", ["clock"] = "くろっく", ["chrono"] = "くろの", ["chronicle"] = "くろにくる",
        ["future"] = "ふゅーちゃー", ["past"] = "ぱすと", ["memory"] = "めもりー", ["memories"] = "めもりーず",
        ["story"] = "すとーりー", ["tale"] = "ている", ["legend"] = "れじぇんど", ["myth"] = "みす",
        ["music"] = "みゅーじっく", ["song"] = "そんぐ", ["melody"] = "めろでぃー", ["rhythm"] = "りずむ",
        ["beat"] = "びーと", ["sound"] = "さうんど", ["voice"] = "ぼいす", ["echo"] = "えこー",
        ["dance"] = "だんす", ["dancing"] = "だんしんぐ", ["party"] = "ぱーてぃー", ["carnival"] = "かーにばる",
        ["festival"] = "ふぇすてぃばる", ["parade"] = "ぱれーど", ["circus"] = "さーかす",
        ["magic"] = "まじっく", ["magical"] = "まじかる", ["miracle"] = "みらくる", ["fantasy"] = "ふぁんたじー",
        ["paradise"] = "ぱらだいす", ["wonder"] = "わんだー", ["wonderland"] = "わんだーらんど",
        ["secret"] = "しーくれっと", ["mystery"] = "みすてりー", ["phantom"] = "ふぁんとむ",
        ["ghost"] = "ごーすと", ["rule"] = "るーる", ["vampire"] = "ゔぁんぱいあ",
        ["devil"] = "でびる", ["demon"] = "でーもん", ["monster"] = "もんすたー", ["witch"] = "うぃっち",
        ["fairy"] = "ふぇありー", ["princess"] = "ぷりんせす", ["prince"] = "ぷりんす", ["hero"] = "ひーろー",
        ["alice"] = "ありす", ["cinderella"] = "しんでれら", ["salamander"] = "さらまんだー",
        ["chimera"] = "きめら", ["dilemma"] = "じれんま", ["telepathy"] = "てれぱしー",
        ["marshmallow"] = "ましゅまろ", ["science"] = "さいえんす", ["animal"] = "あにまる",
        ["android"] = "あんどろいど", ["undercover"] = "あんだーかばー", ["streaming"] = "すとりーみんぐ",
        ["hole"] = "ほーる", ["reloaded"] = "りろーでっど", ["explore"] = "えくすぷろーら",
        ["happy"] = "はっぴー", ["smile"] = "すまいる", ["sweet"] = "すいーと", ["sugar"] = "しゅがー",
        ["candy"] = "きゃんでぃ", ["honey"] = "はにー", ["chocolate"] = "ちょこれーと",
        ["crazy"] = "くれいじー", ["mad"] = "まっど", ["chaos"] = "かおす", ["panic"] = "ぱにっく",
        ["happy"] = "はっぴー", ["sad"] = "さっど", ["cry"] = "くらい", ["tear"] = "てぃあ", ["tears"] = "てぃあーず",
        ["eternal"] = "えたーなる", ["eternity"] = "えたにてぃ", ["infinite"] = "いんふぃにっと",
        ["infinity"] = "いんふぃにてぃ", ["destiny"] = "ですてぃにー", ["fate"] = "ふぇいと",
        ["freedom"] = "ふりーだむ", ["free"] = "ふりー", ["dive"] = "だいぶ", ["drive"] = "どらいぶ",
        ["run"] = "らん", ["running"] = "らんにんぐ", ["rush"] = "らっしゅ", ["dash"] = "だっしゅ",
        ["flash"] = "ふらっしゅ", ["crash"] = "くらっしゅ", ["break"] = "ぶれいく", ["breaker"] = "ぶれいかー",
        ["burst"] = "ばーすと", ["blast"] = "ぶらすと", ["blade"] = "ぶれーど", ["sword"] = "そーど",
        ["galaxy"] = "ぎゃらくしー", ["cosmos"] = "こすもす", ["cosmic"] = "こずみっく",
        ["universe"] = "ゆにばーす", ["space"] = "すぺーす", ["eclipse"] = "えくりぷす",
        ["horizon"] = "ほらいずん", ["labyrinth"] = "らびりんす", ["dimension"] = "でぃめんしょん",
        ["symphony"] = "しんふぉにー", ["harmony"] = "はーもにー", ["requiem"] = "れくいえむ",
        ["overture"] = "おーばーちゅあ", ["finale"] = "ふぃなーれ", ["encore"] = "あんこーる",
        ["prelude"] = "ぷれりゅーど", ["nocturne"] = "のくたーん", ["valkyrie"] = "ゔぁるきりー",
        ["revolution"] = "れぼりゅーしょん", ["evolution"] = "えぼりゅーしょん",
        ["illusion"] = "いりゅーじょん", ["emotion"] = "えもーしょん", ["passion"] = "ぱっしょん",
        ["mission"] = "みっしょん", ["action"] = "あくしょん", ["station"] = "すてーしょん",
        ["nation"] = "ねーしょん", ["creation"] = "くりえーしょん", ["sensation"] = "せんせーしょん",
        ["summer"] = "さまー", ["winter"] = "うぃんたー", ["spring"] = "すぷりんぐ", ["autumn"] = "おーたむ",
        ["flower"] = "ふらわー", ["cherry"] = "ちぇりー", ["rose"] = "ろーず", ["bloom"] = "ぶるーむ",
        ["little"] = "りとる", ["big"] = "びっぐ", ["small"] = "すもーる", ["new"] = "にゅー",
        ["old"] = "おーるど", ["last"] = "らすと", ["final"] = "ふぁいなる", ["start"] = "すたーと",
        ["begin"] = "びぎん", ["open"] = "おーぷん", ["close"] = "くろーず", ["hello"] = "はろー",
        ["goodbye"] = "ぐっばい", ["bye"] = "ばい", ["please"] = "ぷりーず", ["thank"] = "さんく",
        ["thanks"] = "さんくす", ["sorry"] = "そーりー", ["ok"] = "おーけー", ["okay"] = "おーけー",
        ["go"] = "ごー", ["come"] = "かむ", ["get"] = "げっと", ["take"] = "ていく", ["give"] = "ぎぶ",
        ["know"] = "のう", ["think"] = "しんく", ["see"] = "しー", ["look"] = "るっく",
        ["find"] = "ふぁいんど", ["feel"] = "ふぃーる", ["play"] = "ぷれい", ["player"] = "ぷれいやー",
        ["game"] = "げーむ", ["stage"] = "すてーじ", ["level"] = "れべる", ["boss"] = "ぼす",
        ["speed"] = "すぴーど", ["fast"] = "ふぁすと", ["slow"] = "すろー", ["hard"] = "はーど",
        ["core"] = "こあ", ["hardcore"] = "はーどこあ", ["nightcore"] = "ないとこあ",
        ["rock"] = "ろっく", ["pop"] = "ぽっぷ", ["jpop"] = "じぇーぽっぷ", ["jazz"] = "じゃず",
        ["electro"] = "えれくとろ", ["techno"] = "てくの", ["trance"] = "とらんす",
        ["house"] = "はうす", ["dubstep"] = "だぶすてっぷ", ["classic"] = "くらしっく",
        ["remix"] = "りみっくす", ["bootleg"] = "ぶーとれぐ", ["edit"] = "えでぃっと",
        ["ver"] = "ばーじょん", ["version"] = "ばーじょん", ["mix"] = "みっくす",
        ["feat"] = "ふぃーと", ["vs"] = "ばーさす", ["full"] = "ふる", ["short"] = "しょーと",
        ["long"] = "ろんぐ", ["extended"] = "えくすてんでっど", ["cut"] = "かっと",
        ["size"] = "さいず", ["tv"] = "てぃーびー", ["op"] = "おーぴー", ["ed"] = "いーでぃー",
        ["bgm"] = "びーじーえむ", ["dj"] = "でぃーじぇい", ["mc"] = "えむしー", ["ai"] = "えーあい",
        ["vr"] = "ぶいあーる", ["rpg"] = "あーるぴーじー", ["jk"] = "じぇーけー", ["ng"] = "えぬじー",
        ["gg"] = "じーじー", ["osu"] = "おす", ["taiko"] = "たいこ", ["miku"] = "みく",
        ["hatsune"] = "はつね", ["teto"] = "てと", ["kasane"] = "かさね", ["kaito"] = "かいと",
        ["len"] = "れん", ["rin"] = "りん", ["luka"] = "るか", ["gumi"] = "ぐみ",
        ["super"] = "すーぱー", ["ultra"] = "うるとら", ["hyper"] = "はいぱー", ["mega"] = "めが",
        ["giga"] = "ぎが", ["neo"] = "ねお", ["zero"] = "ぜろ", ["alpha"] = "あるふぁ",
        ["beta"] = "べーた", ["gamma"] = "がんま", ["delta"] = "でるた", ["omega"] = "おめが",
        ["sigma"] = "しぐま", ["nova"] = "のゔぁ", ["aria"] = "ありあ", ["aurora"] = "おーろら",
        ["palette"] = "ぱれっと", ["aqua"] = "あくあ", ["marine"] = "まりん", ["ocean"] = "おーしゃん",
        ["sea"] = "しー", ["wave"] = "うぇーぶ", ["crystal"] = "くりすたる", ["diamond"] = "だいやもんど",
        ["prism"] = "ぷりずむ", ["mirror"] = "みらー", ["glass"] = "ぐらす", ["clock"] = "くろっく",
        ["bell"] = "べる", ["ring"] = "りんぐ", ["crown"] = "くらうん", ["throne"] = "すろーん",
        ["castle"] = "きゃっする", ["garden"] = "がーでん", ["forest"] = "ふぉれすと",
        ["city"] = "してぃ", ["town"] = "たうん", ["street"] = "すとりーと", ["road"] = "ろーど",
        ["bridge"] = "ぶりっじ", ["tower"] = "たわー", ["gate"] = "げーと", ["door"] = "どあ",
        ["room"] = "るーむ", ["school"] = "すくーる", ["class"] = "くらす", ["club"] = "くらぶ",
        ["day"] = "でい", ["days"] = "でいず", ["today"] = "とぅでい", ["tomorrow"] = "とぅもろー",
        ["tonight"] = "とぅないと", ["morning"] = "もーにんぐ", ["evening"] = "いぶにんぐ",
        ["midnight"] = "みっどないと", ["twilight"] = "とわいらいと", ["sunset"] = "さんせっと",
        ["sunrise"] = "さんらいず", ["dawn"] = "どーん", ["dusk"] = "だすく",
        ["kiss"] = "きす", ["hug"] = "はぐ", ["touch"] = "たっち", ["hold"] = "ほーるど",
        ["hand"] = "はんど", ["hands"] = "はんず", ["eye"] = "あい", ["eyes"] = "あいず",
        ["face"] = "ふぇいす", ["name"] = "ねーむ", ["word"] = "わーど", ["words"] = "わーず",
        ["truth"] = "とぅるーす", ["lie"] = "らい", ["lies"] = "らいず", ["fake"] = "ふぇいく",
        ["real"] = "りある", ["true"] = "とぅるー", ["false"] = "ふぉるす", ["pure"] = "ぴゅあ",
        ["brave"] = "ぶれいぶ", ["wild"] = "わいるど", ["free"] = "ふりー", ["cool"] = "くーる",
        ["hot"] = "ほっと", ["cold"] = "こーるど", ["warm"] = "うぉーむ", ["soft"] = "そふと",
        ["loud"] = "らうど", ["silent"] = "さいれんと", ["silence"] = "さいれんす",
        ["quiet"] = "くわいえっと", ["alone"] = "あろーん", ["lonely"] = "ろんりー",
        ["together"] = "とぅげざー", ["friend"] = "ふれんど", ["friends"] = "ふれんどず",
        ["enemy"] = "えねみー", ["battle"] = "ばとる", ["fight"] = "ふぁいと", ["war"] = "うぉー",
        ["peace"] = "ぴーす", ["victory"] = "びくとりー", ["win"] = "うぃん", ["winner"] = "うぃなー",
        ["lose"] = "るーず", ["lost"] = "ろすと", ["fall"] = "ふぉーる", ["fallen"] = "ふぉーれん",
        ["rise"] = "らいず", ["rising"] = "らいじんぐ", ["awake"] = "あうぇいく", ["awaken"] = "あうぇいくん",
        ["sleep"] = "すりーぷ", ["sleeping"] = "すりーぴんぐ", ["wake"] = "うぇいく",
        ["jump"] = "じゃんぷ", ["step"] = "すてっぷ", ["turn"] = "たーん", ["spin"] = "すぴん",
        ["shake"] = "しぇいく", ["move"] = "むーぶ", ["stop"] = "すとっぷ", ["wait"] = "うぇいと",
        ["stay"] = "すてい", ["leave"] = "りーぶ", ["return"] = "りたーん", ["escape"] = "えすけーぷ",
        ["chase"] = "ちぇいす", ["catch"] = "きゃっち", ["shoot"] = "しゅーと", ["shot"] = "しょっと",
        ["hit"] = "ひっと", ["strike"] = "すとらいく", ["punch"] = "ぱんち", ["slash"] = "すらっしゅ",
        ["cut"] = "かっと", ["kill"] = "きる", ["killer"] = "きらー", ["save"] = "せーぶ",
        ["help"] = "へるぷ", ["wish"] = "うぃっしゅ", ["hope"] = "ほーぷ", ["pray"] = "ぷれい",
        ["prayer"] = "ぷれいやー", ["believe"] = "びりーぶ", ["trust"] = "とらすと",
        ["promise"] = "ぷろみす", ["forget"] = "ふぉーげっと", ["miss"] = "みす",
        ["need"] = "にーど", ["want"] = "うぉんと", ["like"] = "らいく", ["hate"] = "へいと",
        ["style"] = "すたいる", ["type"] = "たいぷ", ["mode"] = "もーど", ["form"] = "ふぉーむ",
        ["power"] = "ぱわー", ["force"] = "ふぉーす", ["energy"] = "えなじー", ["limit"] = "りみっと",
        ["max"] = "まっくす", ["mini"] = "みに", ["plus"] = "ぷらす", ["minus"] = "まいなす",
        ["double"] = "だぶる", ["triple"] = "とりぷる", ["single"] = "しんぐる", ["solo"] = "そろ",
        ["duo"] = "でゅお", ["trio"] = "とりお", ["band"] = "ばんど", ["live"] = "らいぶ",
        ["show"] = "しょー", ["time"] = "たいむ", ["check"] = "ちぇっく", ["ready"] = "れでぃ",
        ["set"] = "せっと", ["start"] = "すたーと", ["finish"] = "ふぃにっしゅ", ["clear"] = "くりあ",
        ["perfect"] = "ぱーふぇくと", ["special"] = "すぺしゃる", ["normal"] = "のーまる",
        ["extra"] = "えくすとら", ["bonus"] = "ぼーなす", ["lucky"] = "らっきー", ["luck"] = "らっく",
        ["chance"] = "ちゃんす", ["choice"] = "ちょいす", ["change"] = "ちぇんじ",
        ["zero"] = "ぜろ", ["unknown"] = "あんのうん", ["untitled"] = "あんたいとるど",
        ["another"] = "あなざー", ["other"] = "あざー", ["same"] = "せいむ", ["different"] = "でぃふぁれんと",
        ["beautiful"] = "びゅーてぃふる", ["wonderful"] = "わんだふる", ["colorful"] = "からふる",
        ["shining"] = "しゃいにんぐ", ["shine"] = "しゃいん", ["glow"] = "ぐろう", ["sparkle"] = "すぱーくる",
        ["twinkle"] = "とぅいんくる", ["glitter"] = "ぐりったー", ["radiant"] = "れでぃあんと"
    };

    // 日本語ローマ字テーブル（最長一致用）
    private static readonly (string Romaji, string Kana)[] RomajiTable =
    {
        ("ltsu", "っ"), ("xtsu", "っ"),
        ("sha", "しゃ"), ("shi", "し"), ("shu", "しゅ"), ("she", "しぇ"), ("sho", "しょ"),
        ("chi", "ち"), ("cha", "ちゃ"), ("chu", "ちゅ"), ("che", "ちぇ"), ("cho", "ちょ"),
        ("tsu", "つ"),
        ("kya", "きゃ"), ("kyu", "きゅ"), ("kyo", "きょ"),
        ("gya", "ぎゃ"), ("gyu", "ぎゅ"), ("gyo", "ぎょ"),
        ("sya", "しゃ"), ("syu", "しゅ"), ("syo", "しょ"),
        ("zya", "じゃ"), ("zyu", "じゅ"), ("zyo", "じょ"),
        ("jya", "じゃ"), ("jyu", "じゅ"), ("jyo", "じょ"),
        ("tya", "ちゃ"), ("tyu", "ちゅ"), ("tyo", "ちょ"),
        ("dya", "ぢゃ"), ("dyu", "ぢゅ"), ("dyo", "ぢょ"),
        ("nya", "にゃ"), ("nyu", "にゅ"), ("nyo", "にょ"),
        ("hya", "ひゃ"), ("hyu", "ひゅ"), ("hyo", "ひょ"),
        ("bya", "びゃ"), ("byu", "びゅ"), ("byo", "びょ"),
        ("pya", "ぴゃ"), ("pyu", "ぴゅ"), ("pyo", "ぴょ"),
        ("mya", "みゃ"), ("myu", "みゅ"), ("myo", "みょ"),
        ("rya", "りゃ"), ("ryu", "りゅ"), ("ryo", "りょ"),
        ("fya", "ふゃ"), ("fyu", "ふゅ"), ("fyo", "ふょ"),
        ("ja", "じゃ"), ("ji", "じ"), ("ju", "じゅ"), ("je", "じぇ"), ("jo", "じょ"),
        ("fa", "ふぁ"), ("fi", "ふぃ"), ("fu", "ふ"), ("fe", "ふぇ"), ("fo", "ふぉ"),
        ("ka", "か"), ("ki", "き"), ("ku", "く"), ("ke", "け"), ("ko", "こ"),
        ("ga", "が"), ("gi", "ぎ"), ("gu", "ぐ"), ("ge", "げ"), ("go", "ご"),
        ("sa", "さ"), ("si", "し"), ("su", "す"), ("se", "せ"), ("so", "そ"),
        ("za", "ざ"), ("zi", "じ"), ("zu", "ず"), ("ze", "ぜ"), ("zo", "ぞ"),
        ("ta", "た"), ("ti", "ち"), ("tu", "つ"), ("te", "て"), ("to", "と"),
        ("da", "だ"), ("di", "ぢ"), ("du", "づ"), ("de", "で"), ("do", "ど"),
        ("na", "な"), ("ni", "に"), ("nu", "ぬ"), ("ne", "ね"), ("no", "の"),
        ("ha", "は"), ("hi", "ひ"), ("hu", "ふ"), ("he", "へ"), ("ho", "ほ"),
        ("ba", "ば"), ("bi", "び"), ("bu", "ぶ"), ("be", "べ"), ("bo", "ぼ"),
        ("pa", "ぱ"), ("pi", "ぴ"), ("pu", "ぷ"), ("pe", "ぺ"), ("po", "ぽ"),
        ("ma", "ま"), ("mi", "み"), ("mu", "む"), ("me", "め"), ("mo", "も"),
        ("ya", "や"), ("yu", "ゆ"), ("yo", "よ"),
        ("ra", "ら"), ("ri", "り"), ("ru", "る"), ("re", "れ"), ("ro", "ろ"),
        ("wa", "わ"), ("wi", "うぃ"), ("we", "うぇ"), ("wo", "を"),
        ("nn", "ん"),
        ("a", "あ"), ("i", "い"), ("u", "う"), ("e", "え"), ("o", "お")
    };

    /// <summary>
    /// 文字列中の英単語・ローマ字部分をすべてひらがな読みに変換して返します。
    /// 日本語（ひらがな・カタカナ・漢字）や数字・記号はそのまま保持します。
    /// </summary>
    public static string ConvertLatinSegmentsToHiragana(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        // "O-Ku-Ri-Mo-No" のように1音節ずつハイフン区切りされたローマ字表記を事前に結合判定
        string preprocessed = CollapseHyphenatedRomaji(input);

        return WordOrSegmentRegex.Replace(preprocessed, match =>
        {
            string rawWord = match.Value;
            return ConvertToken(rawWord);
        });
    }

    private static string CollapseHyphenatedRomaji(string input)
    {
        // 例: "O-Ku-Ri-Mo-No" のような2〜3文字ハイフン連鎖をローマ字として結合できる場合のみ結合
        return Regex.Replace(input, @"\b([A-Za-z]{1,3}(?:-[A-Za-z]{1,3}){2,})\b", m =>
        {
            string joined = m.Value.Replace("-", "");
            if (TryConvertPureRomaji(joined.ToLowerInvariant(), out string kana))
            {
                return kana;
            }
            return m.Value;
        });
    }

    private static string ConvertToken(string rawToken)
    {
        // 1. そのまま辞書一致（例: "I'm", "INTERNET", "Möbius"）
        string asciiNorm = NormalizeLatinDiacritics(rawToken);
        string lower = asciiNorm.ToLowerInvariant();
        if (WordDict.TryGetValue(lower, out string? direct))
        {
            return direct;
        }

        // 2. Leet表記（数字混在英単語: N3XT -> NEXT, C0L0R -> COLOR, PL4N3T -> PLANET）を正規化して辞書チェック
        string deleet = NormalizeLeetIfApplicable(lower);
        if (deleet != lower && WordDict.TryGetValue(deleet, out string? deleetDirect))
        {
            return deleetDirect;
        }

        // 3. キャメルケース分割（例: "GoodBounce", "BlingBang"）
        string[] camelParts = CamelSplitRegex.Split(asciiNorm);
        if (camelParts.Length > 1)
        {
            var sb = new StringBuilder();
            foreach (string part in camelParts)
            {
                if (!string.IsNullOrEmpty(part))
                {
                    sb.Append(ConvertSingleWord(part.ToLowerInvariant()));
                }
            }
            return sb.ToString();
        }

        return ConvertSingleWord(deleet);
    }

    private static string ConvertSingleWord(string lowerWord)
    {
        string clean = lowerWord.Trim('\'');
        if (string.IsNullOrEmpty(clean)) return "";

        // 1. 辞書直接ヒット
        if (WordDict.TryGetValue(clean, out string? exact))
        {
            return exact;
        }

        // 2. 単文字アルファベット（例: "T" -> "てぃー"）
        if (clean.Length == 1 && SingleLetterReading.TryGetValue(clean[0], out string? single))
        {
            return single;
        }

        // 3. 複数形 / 過去形 / 進行形の基本活用チェック
        if (clean.Length > 4 && clean.EndsWith("s", StringComparison.Ordinal)
            && WordDict.TryGetValue(clean[..^1], out string? singular))
        {
            return singular + "ず";
        }
        if (clean.Length > 5 && clean.EndsWith("ed", StringComparison.Ordinal)
            && WordDict.TryGetValue(clean[..^2], out string? baseEd))
        {
            return baseEd + "ど";
        }
        if (clean.Length > 5 && clean.EndsWith("ing", StringComparison.Ordinal))
        {
            string stem = clean[..^3];
            if (WordDict.TryGetValue(stem, out string? baseIng))
            {
                return baseIng + "いんぐ";
            }
            if (WordDict.TryGetValue(stem + "e", out string? baseIngE))
            {
                return baseIngE + "いんぐ";
            }
        }

        // 4. 複合語分割（例: "GOODBOUNCE" -> "good"+"bounce", "KINGWORLD" -> "king"+"world"）
        if (clean.Length >= 6 && TrySplitKnownCompound(clean, out string compoundKana))
        {
            return compoundKana;
        }

        // 5. 純粋な日本語ローマ字構造に一致する場合（例: YAMERO, HIBANA, BAKENOHANA, WAO, NYAN）
        if (TryConvertPureRomaji(clean, out string romajiKana))
        {
            return romajiKana;
        }

        // 6. 子音のみの短い略語（2〜4文字、例: "BPM", "TV", "DJ", "RNG"）は1文字ずつアルファベット読み
        if (clean.Length is >= 2 and <= 4 && !clean.Any(IsVowelOrY))
        {
            var sbAcronym = new StringBuilder();
            foreach (char c in clean)
            {
                sbAcronym.Append(SingleLetterReading.TryGetValue(c, out string? r) ? r : c.ToString());
            }
            return sbAcronym.ToString();
        }

        // 7. 英語フォニックス（Grapheme-to-Kana）ルール変換
        return ConvertEnglishPhonicsToHiragana(clean);
    }

    private static bool TrySplitKnownCompound(string word, out string kana)
    {
        kana = "";
        for (int split = 3; split <= word.Length - 3; split++)
        {
            string left = word[..split];
            string right = word[split..];
            if (WordDict.TryGetValue(left, out string? lk) && WordDict.TryGetValue(right, out string? rk))
            {
                kana = lk + rk;
                return true;
            }
        }
        return false;
    }

    private static bool TryConvertPureRomaji(string word, out string kana)
    {
        kana = "";
        if (string.IsNullOrEmpty(word)) return false;

        // 英語特有の文字（c単独, l, q, v, x）を含む場合はローマ字とみなさない（chi/cha等除く）
        for (int k = 0; k < word.Length; k++)
        {
            char c = word[k];
            if (c is 'l' or 'q' or 'v' or 'x' or < 'a' or > 'z')
            {
                return false;
            }
        }

        var sb = new StringBuilder();
        int i = 0;
        int n = word.Length;

        while (i < n)
        {
            // 促音（同じ子音の連続: kk, tt, pp, ss, bb, gg 等。n は除く）
            if (i + 1 < n && word[i] == word[i + 1] && word[i] is not ('a' or 'i' or 'u' or 'e' or 'o' or 'n'))
            {
                sb.Append('っ');
                i++;
                continue;
            }

            bool matched = false;
            foreach (var (rom, hira) in RomajiTable)
            {
                if (i + rom.Length <= n && string.CompareOrdinal(word, i, rom, 0, rom.Length) == 0)
                {
                    sb.Append(hira);
                    i += rom.Length;
                    matched = true;
                    break;
                }
            }

            if (matched) continue;

            // 撥音 'n'（末尾、または次が母音・y以外）
            if (word[i] == 'n' && (i + 1 == n || word[i + 1] is not ('a' or 'i' or 'u' or 'e' or 'o' or 'y')))
            {
                sb.Append('ん');
                i++;
                continue;
            }

            return false;
        }

        kana = sb.ToString();
        return kana.Length > 0;
    }

    /// <summary>
    /// 辞書未登録の英単語に対する発音ベースのひらがな変換エンジン。
    /// </summary>
    private static string ConvertEnglishPhonicsToHiragana(string word)
    {
        var sb = new StringBuilder();
        int i = 0;
        int n = word.Length;

        while (i < n)
        {
            int rem = n - i;

            // 語尾の特定サフィックス
            if (rem == 4 && MatchAt(word, i, "tion")) { sb.Append("しょん"); i += 4; continue; }
            if (rem == 4 && MatchAt(word, i, "sion")) { sb.Append("じょん"); i += 4; continue; }
            if (rem == 4 && MatchAt(word, i, "ture")) { sb.Append("ちゃー"); i += 4; continue; }
            if (rem == 4 && MatchAt(word, i, "ment")) { sb.Append("めんと"); i += 4; continue; }
            if (rem == 4 && MatchAt(word, i, "ness")) { sb.Append("ねす"); i += 4; continue; }
            if (rem == 4 && MatchAt(word, i, "less")) { sb.Append("れす"); i += 4; continue; }
            if (rem == 3 && MatchAt(word, i, "ful")) { sb.Append("ふる"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "ing")) { sb.Append("いんぐ"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "ble")) { sb.Append("ぶる"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "ple")) { sb.Append("ぷる"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "tle")) { sb.Append("とる"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "cle")) { sb.Append("くる"); i += 3; continue; }
            if (rem == 3 && MatchAt(word, i, "dle")) { sb.Append("どる"); i += 3; continue; }

            // 4文字パタン
            if (MatchAt(word, i, "ight")) { sb.Append("あいと"); i += 4; continue; }
            if (MatchAt(word, i, "eigh")) { sb.Append("えい"); i += 4; continue; }
            if (MatchAt(word, i, "ough")) { sb.Append("おー"); i += 4; continue; }
            if (MatchAt(word, i, "augh")) { sb.Append("おー"); i += 4; continue; }
            if (MatchAt(word, i, "ould")) { sb.Append("うっど"); i += 4; continue; }

            // 3文字パタン
            if (MatchAt(word, i, "tch")) { sb.Append("っち"); i += 3; continue; }
            if (MatchAt(word, i, "igh")) { sb.Append("あい"); i += 3; continue; }
            if (MatchAt(word, i, "air")) { sb.Append("えあ"); i += 3; continue; }
            if (MatchAt(word, i, "ear")) { sb.Append("いあ"); i += 3; continue; }
            if (MatchAt(word, i, "eer")) { sb.Append("いあ"); i += 3; continue; }
            if (MatchAt(word, i, "our")) { sb.Append("あわ"); i += 3; continue; }
            if (MatchAt(word, i, "ire")) { sb.Append("あいあ"); i += 3; continue; }
            if (MatchAt(word, i, "ore")) { sb.Append("おあ"); i += 3; continue; }
            if (MatchAt(word, i, "ure")) { sb.Append("ゆあ"); i += 3; continue; }

            // 語頭黙字
            if (i == 0 && MatchAt(word, i, "kn")) { i += 1; continue; } // knife -> n...
            if (i == 0 && MatchAt(word, i, "wr")) { i += 1; continue; } // write -> r...
            if (i == 0 && MatchAt(word, i, "ps")) { i += 1; continue; } // psycho -> s...

            // 子音2文字クラスター + 後続母音
            if (MatchAt(word, i, "sh"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "しゃ", "し", "しゅ", "しぇ", "しょ", "しゅ");
                continue;
            }
            if (MatchAt(word, i, "ch"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "ちゃ", "ち", "ちゅ", "ちぇ", "ちょ", "っち");
                continue;
            }
            if (MatchAt(word, i, "th"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "さ", "し", "す", "せ", "そ", "す");
                continue;
            }
            if (MatchAt(word, i, "ph"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "ふぁ", "ふぃ", "ふ", "ふぇ", "ふぉ", "ふ");
                continue;
            }
            if (MatchAt(word, i, "wh"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "ほわ", "うぃ", "ふ", "うぇ", "ほ", "う");
                continue;
            }
            if (MatchAt(word, i, "qu"))
            {
                i += 2;
                i += AppendConsonantWithVowel(sb, word, i, "くわ", "くぃ", "く", "くぇ", "くぉ", "く");
                continue;
            }
            if (MatchAt(word, i, "ck"))
            {
                sb.Append("っく");
                i += 2;
                continue;
            }
            if (MatchAt(word, i, "ng"))
            {
                sb.Append("んぐ");
                i += 2;
                continue;
            }
            if (MatchAt(word, i, "gh"))
            {
                if (i == 0)
                {
                    i += 2;
                    i += AppendConsonantWithVowel(sb, word, i, "が", "ぎ", "ぐ", "げ", "ご", "ぐ");
                }
                else
                {
                    i += 2; // 語中・語尾の gh は原則黙字
                }
                continue;
            }

            // 母音2文字組 / R母音
            if (MatchAt(word, i, "ee") || MatchAt(word, i, "ea")) { sb.Append("いー"); i += 2; continue; }
            if (MatchAt(word, i, "oo")) { sb.Append("うー"); i += 2; continue; }
            if (MatchAt(word, i, "ai") || MatchAt(word, i, "ay")) { sb.Append("えい"); i += 2; continue; }
            if (MatchAt(word, i, "au") || MatchAt(word, i, "aw")) { sb.Append("おー"); i += 2; continue; }
            if (MatchAt(word, i, "oi") || MatchAt(word, i, "oy")) { sb.Append("おい"); i += 2; continue; }
            if (MatchAt(word, i, "ou") || MatchAt(word, i, "ow")) { sb.Append("あう"); i += 2; continue; }
            if (MatchAt(word, i, "oa")) { sb.Append("おー"); i += 2; continue; }
            if (MatchAt(word, i, "ie")) { sb.Append("いー"); i += 2; continue; }
            if (MatchAt(word, i, "ue")) { sb.Append("うー"); i += 2; continue; }
            if (MatchAt(word, i, "ar") && (i + 2 == n || !IsVowel(word[i + 2]))) { sb.Append("あー"); i += 2; continue; }
            if ((MatchAt(word, i, "er") || MatchAt(word, i, "ir") || MatchAt(word, i, "ur"))
                && (i + 2 == n || !IsVowel(word[i + 2])))
            {
                sb.Append("あー");
                i += 2;
                continue;
            }
            if (MatchAt(word, i, "or") && (i + 2 == n || !IsVowel(word[i + 2]))) { sb.Append("おー"); i += 2; continue; }

            char c = word[i];

            // 語末のサイレント e（長さ3以上で直前が子音の場合）
            if (c == 'e' && i == n - 1 && n >= 3 && !IsVowel(word[i - 1]))
            {
                i++;
                continue;
            }

            // 単独母音
            switch (c)
            {
                case 'a': sb.Append('あ'); i++; continue;
                case 'i': sb.Append('い'); i++; continue;
                case 'u': sb.Append('う'); i++; continue;
                case 'e': sb.Append('え'); i++; continue;
                case 'o': sb.Append('お'); i++; continue;
                case 'y':
                    if (i + 1 < n && IsVowel(word[i + 1]))
                    {
                        i++;
                        i += AppendConsonantWithVowel(sb, word, i, "や", "い", "ゆ", "いぇ", "よ", "い");
                    }
                    else
                    {
                        sb.Append(i == n - 1 ? "いー" : "い");
                        i++;
                    }
                    continue;
            }

            // 同じ子音の連続は片方をスキップ（英語の ll, tt, pp, ss, mm, nn 等）
            if (i + 1 < n && word[i + 1] == c && c is >= 'a' and <= 'z')
            {
                if (c is 't' or 'p' or 'k' or 'c' && i > 0 && IsVowel(word[i - 1]))
                {
                    sb.Append('っ');
                }
                i++;
                continue;
            }

            // 単子音 + 後続母音
            i++;
            switch (c)
            {
                case 'b': i += AppendConsonantWithVowel(sb, word, i, "ば", "び", "ぶ", "べ", "ぼ", "ぶ"); break;
                case 'c':
                    if (i < n && word[i] is 'e' or 'i' or 'y')
                    {
                        i += AppendConsonantWithVowel(sb, word, i, "さ", "し", "す", "せ", "そ", "す");
                    }
                    else
                    {
                        i += AppendConsonantWithVowel(sb, word, i, "か", "き", "く", "け", "こ", "く");
                    }
                    break;
                case 'd': i += AppendConsonantWithVowel(sb, word, i, "だ", "でぃ", "どぅ", "で", "ど", "ど"); break;
                case 'f': i += AppendConsonantWithVowel(sb, word, i, "ふぁ", "ふぃ", "ふ", "ふぇ", "ふぉ", "ふ"); break;
                case 'g':
                    if (i < n && word[i] is 'e' or 'i' or 'y')
                    {
                        i += AppendConsonantWithVowel(sb, word, i, "じゃ", "じ", "じゅ", "じぇ", "じょ", "じ");
                    }
                    else
                    {
                        i += AppendConsonantWithVowel(sb, word, i, "が", "ぎ", "ぐ", "げ", "ご", "ぐ");
                    }
                    break;
                case 'h': i += AppendConsonantWithVowel(sb, word, i, "は", "ひ", "ふ", "へ", "ほ", ""); break;
                case 'j': i += AppendConsonantWithVowel(sb, word, i, "じゃ", "じ", "じゅ", "じぇ", "じょ", "じ"); break;
                case 'k': i += AppendConsonantWithVowel(sb, word, i, "か", "き", "く", "け", "こ", "く"); break;
                case 'l':
                case 'r': i += AppendConsonantWithVowel(sb, word, i, "ら", "り", "る", "れ", "ろ", "る"); break;
                case 'm': i += AppendConsonantWithVowel(sb, word, i, "ま", "み", "む", "め", "も", "む"); break;
                case 'n': i += AppendConsonantWithVowel(sb, word, i, "な", "に", "ぬ", "ね", "の", "ん"); break;
                case 'p': i += AppendConsonantWithVowel(sb, word, i, "ぱ", "ぴ", "ぷ", "ぺ", "ぽ", "ぷ"); break;
                case 'q': i += AppendConsonantWithVowel(sb, word, i, "くぁ", "くぃ", "く", "くぇ", "くぉ", "く"); break;
                case 's': i += AppendConsonantWithVowel(sb, word, i, "さ", "し", "す", "せ", "そ", "す"); break;
                case 't': i += AppendConsonantWithVowel(sb, word, i, "た", "てぃ", "とぅ", "て", "と", "と"); break;
                case 'v': i += AppendConsonantWithVowel(sb, word, i, "ば", "び", "ぶ", "べ", "ぼ", "ぶ"); break;
                case 'w': i += AppendConsonantWithVowel(sb, word, i, "わ", "うぃ", "う", "うぇ", "うぉ", "う"); break;
                case 'x': sb.Append("くす"); break;
                case 'z': i += AppendConsonantWithVowel(sb, word, i, "ざ", "じ", "ず", "ぜ", "ぞ", "ず"); break;
                default:
                    if (char.IsDigit(c)) sb.Append(c);
                    break;
            }
        }

        return sb.ToString();
    }

    private static int AppendConsonantWithVowel(
        StringBuilder sb,
        string word,
        int idx,
        string a,
        string iStr,
        string u,
        string e,
        string o,
        string bare)
    {
        if (idx >= word.Length)
        {
            sb.Append(bare);
            return 0;
        }

        // 末尾のサイレント e なら母音消費せず子音単体扱い（例: "make" の k+e）
        if (word[idx] == 'e' && idx == word.Length - 1 && word.Length >= 3)
        {
            sb.Append(bare);
            return 1;
        }

        switch (word[idx])
        {
            case 'a':
                // "ai"/"ay" や "au"/"aw" や "ar"+子音 の場合は二重母音に譲るため単純結合しない
                if (idx + 1 < word.Length && word[idx + 1] is 'i' or 'y')
                {
                    sb.Append(e).Append('い');
                    return 2;
                }
                if (idx + 1 < word.Length && word[idx + 1] is 'u' or 'w')
                {
                    sb.Append(o).Append('ー');
                    return 2;
                }
                sb.Append(a);
                return 1;

            case 'i':
                sb.Append(iStr);
                return 1;

            case 'u':
                sb.Append(u);
                return 1;

            case 'e':
                if (idx + 1 < word.Length && word[idx + 1] is 'e' or 'a')
                {
                    sb.Append(iStr).Append('ー');
                    return 2;
                }
                sb.Append(e);
                return 1;

            case 'o':
                if (idx + 1 < word.Length && word[idx + 1] == 'o')
                {
                    sb.Append(u).Append('ー');
                    return 2;
                }
                if (idx + 1 < word.Length && word[idx + 1] is 'u' or 'w')
                {
                    sb.Append(a).Append('う');
                    return 2;
                }
                sb.Append(o);
                return 1;

            default:
                sb.Append(bare);
                return 0;
        }
    }

    private static bool MatchAt(string s, int index, string pattern) =>
        index + pattern.Length <= s.Length
        && string.CompareOrdinal(s, index, pattern, 0, pattern.Length) == 0;

    private static bool IsVowel(char c) => c is 'a' or 'i' or 'u' or 'e' or 'o';
    private static bool IsVowelOrY(char c) => c is 'a' or 'i' or 'u' or 'e' or 'o' or 'y';

    private static string NormalizeLatinDiacritics(string text)
    {
        string formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (char c in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string NormalizeLeetIfApplicable(string lowerWord)
    {
        bool hasAlpha = false;
        bool hasDigit = false;
        foreach (char c in lowerWord)
        {
            if (c is >= 'a' and <= 'z') hasAlpha = true;
            else if (c is >= '0' and <= '9') hasDigit = true;
        }
        if (!hasAlpha || !hasDigit) return lowerWord;

        // 末尾のみの連番（例: "test01"）は Leet 扱いしない
        int firstDigit = -1;
        int lastAlpha = -1;
        for (int i = 0; i < lowerWord.Length; i++)
        {
            if (char.IsDigit(lowerWord[i]) && firstDigit < 0) firstDigit = i;
            if (lowerWord[i] is >= 'a' and <= 'z') lastAlpha = i;
        }
        if (firstDigit > lastAlpha) return lowerWord;

        var sb = new StringBuilder(lowerWord.Length);
        foreach (char c in lowerWord)
        {
            sb.Append(c switch
            {
                '0' => 'o',
                '1' => 'i',
                '3' => 'e',
                '4' => 'a',
                '5' => 's',
                '7' => 't',
                _ => c
            });
        }
        return sb.ToString();
    }
}

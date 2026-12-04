using System.Text;
using System.Text.RegularExpressions;

namespace BeatmapRespacer.Codex;

/// <summary>English/romaji title fallback for the optional English-aware gojuon order.</summary>
internal static class KanaOrder
{
    private static readonly Regex LatinWords = new(@"[A-Za-z]+", RegexOptions.Compiled);
    private static readonly Dictionary<string,string> Pronunciations = new(StringComparer.OrdinalIgnoreCase)
    {
        ["internet"]="インターネット", ["night"]="ナイト", ["nights"]="ナイツ", ["world"]="ワールド",
        ["music"]="ミュージック", ["love"]="ラブ", ["song"]="ソング", ["songs"]="ソングズ",
        ["blue"]="ブルー", ["star"]="スター", ["stars"]="スターズ", ["beat"]="ビート",
        ["dance"]="ダンス", ["hello"]="ハロー", ["future"]="フューチャー", ["dream"]="ドリーム",
        ["life"]="ライフ", ["time"]="タイム", ["beautiful"]="ビューティフル", ["you"]="ユー",
        ["the"]="ザ", ["of"]="オブ", ["and"]="アンド", ["with"]="ウィズ", ["my"]="マイ",
        ["we"]="ウィ", ["are"]="アー", ["is"]="イズ", ["fire"]="ファイア", ["worlds"]="ワールズ",
        ["yamero"]="ヤメロ"
    };

    private static readonly Dictionary<string,string> Mora = BuildMora();
    private static readonly (string Letters,string Kana)[] Digraphs =
    [
        ("kya","キャ"),("kyu","キュ"),("kyo","キョ"),("sha","シャ"),("shu","シュ"),("sho","ショ"),
        ("cha","チャ"),("chu","チュ"),("cho","チョ"),("ja","ジャ"),("ju","ジュ"),("jo","ジョ"),
        ("rya","リャ"),("ryu","リュ"),("ryo","リョ"),("nya","ニャ"),("nyu","ニュ"),("nyo","ニョ"),
        ("shi","シ"),("chi","チ"),("tsu","ツ"),("tcha","ッチャ"),("tchu","ッチュ"),("tcho","ッチョ"),
        ("dzu","ヅ"),("ji","ジ"),("fu","フ"),("fa","ファ"),("fi","フィ"),("fe","フェ"),("fo","フォ"),
        ("va","ヴァ"),("vi","ヴィ"),("ve","ヴェ"),("vo","ヴォ")
    ];

    public static string EnglishReading(string value) => LatinWords.Replace(value.Normalize(NormalizationForm.FormKC), m => Pronunciations.TryGetValue(m.Value, out string? reading) ? reading : RomanToKana(m.Value));

    private static string RomanToKana(string word)
    {
        string w=word.ToLowerInvariant(); var result=new StringBuilder(); int i=0;
        while(i<w.Length)
        {
            if(i+1<w.Length&&w[i]==w[i+1]&&IsConsonant(w[i])&&w[i]!='n'){result.Append('ッ');i++;continue;}
            if(w[i]=='n'&&(i+1==w.Length||w[i+1]=='\''||!IsVowel(w[i+1])&&w[i+1]!='y')){result.Append('ン');i+=i+1<w.Length&&w[i+1]=='\''?2:1;continue;}
            var digraph=Digraphs.FirstOrDefault(d=>w.AsSpan(i).StartsWith(d.Letters,StringComparison.Ordinal));
            if(digraph.Letters is not null){result.Append(digraph.Kana);i+=digraph.Letters.Length;continue;}
            int matched=0; string? kana=null;
            foreach(int size in new[]{3,2,1})
            {
                if(i+size>w.Length)continue;
                string key=w.Substring(i,size);
                if(Mora.TryGetValue(key,out kana)){matched=size;break;}
            }
            if(matched>0){result.Append(kana);i+=matched;continue;}
            if(w[i]=='-'){result.Append('ー');i++;continue;}
            if(char.IsLetter(w[i])){result.Append(w[i]);i++;}else{result.Append(w[i]);i++;}
        }
        return result.ToString();
    }

    private static Dictionary<string,string> BuildMora()
    {
        var map=new Dictionary<string,string>(StringComparer.Ordinal);
        string[] consonants=["k","g","s","z","t","d","n","h","b","p","m","y","r","w"];
        string[][] rows=
        [
            ["ア","イ","ウ","エ","オ"],["カ","キ","ク","ケ","コ"],["ガ","ギ","グ","ゲ","ゴ"],
            ["サ","シ","ス","セ","ソ"],["ザ","ジ","ズ","ゼ","ゾ"],["タ","チ","ツ","テ","ト"],
            ["ダ","ヂ","ヅ","デ","ド"],["ナ","ニ","ヌ","ネ","ノ"],["ハ","ヒ","フ","ヘ","ホ"],
            ["バ","ビ","ブ","ベ","ボ"],["パ","ピ","プ","ペ","ポ"],["マ","ミ","ム","メ","モ"],
            ["ヤ","イ","ユ","イェ","ヨ"],["ラ","リ","ル","レ","ロ"],["ワ","ウィ","ウ","ウェ","ヲ"]
        ];
        string[] vowels=["a","i","u","e","o"];
        for(int r=0;r<rows.Length;r++)for(int c=0;c<vowels.Length;c++)map[(r==0?"":consonants[r-1])+vowels[c]]=rows[r][c];
        map["si"]="シ";map["ti"]="チ";map["tu"]="ツ";map["zi"]="ジ";map["di"]="ヂ";map["du"]="ヅ";map["hu"]="フ";map["wi"]="ウィ";map["we"]="ウェ";
        return map;
    }

    private static bool IsVowel(char c)=>c is 'a' or 'i' or 'u' or 'e' or 'o';
    private static bool IsConsonant(char c)=>char.IsLetter(c)&&!IsVowel(c);
}

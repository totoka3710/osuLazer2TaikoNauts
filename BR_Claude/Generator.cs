using BeatmapRespacer.Config;
using BeatmapRespacer.Data;

namespace BeatmapRespacer.Logic;

public static class ExitCodes
{
    public const int Success = 0;
    public const int Error = 1;
    public const int Cancelled = 2;
}

/// <summary>設定どおりに全体の生成処理を実行する(GUI / CLI 共通)。</summary>
public static class Generator
{
    /// <param name="confirmDelete">
    /// 「無効のカテゴリーを消去」が ON で削除対象があるときに呼ばれる。削除対象カテゴリー名の一覧を受け取り、
    /// 続行してよければ true を返す。
    /// </param>
    public static int Run(AppConfig cfg, Action<string> log, Func<IReadOnlyList<string>, bool> confirmDelete)
    {
        try
        {
            ConfigManager.Normalize(cfg);
            var paths = ConfigManager.Resolve(cfg);

            if (!File.Exists(paths.RealmPath))
            {
                log("エラー: client.realm が見つかりません: " + paths.RealmPath);
                return ExitCodes.Error;
            }
            if (!Directory.Exists(paths.OsuTaikoPath))
            {
                log("エラー: osuTaiko フォルダーが見つかりません: " + paths.OsuTaikoPath);
                return ExitCodes.Error;
            }
            var manifestPath = Path.Combine(paths.OsuTaikoPath, "manifest.json");
            if (!File.Exists(manifestPath))
            {
                log("エラー: manifest.json が見つかりません(BeatmapLinker を先に実行してください): " + manifestPath);
                return ExitCodes.Error;
            }
            if (string.Equals(paths.OutputRoot, paths.OsuTaikoPath, StringComparison.OrdinalIgnoreCase))
                log("警告: output と osuTaiko が同じフォルダーです。osuTaiko 直下に osuTaiko_* フォルダーが作られます。");

            log("manifest.json を読み込み中...");
            var manifest = ManifestReader.Read(manifestPath, log);
            log($"manifest: {manifest.Count} 件");

            log("client.realm を読み込み中...");
            var library = new RealmMetadataReader(log).Read(paths.RealmPath, paths.OsuTaikoPath, manifest);

            var gen = new DefGenerator(cfg, paths, library, log);
            var plans = gen.BuildPlans();
            LogDisabledReasons(cfg, plans, log);

            // 無効カテゴリーの消去
            if (cfg.General.DeleteDisabledCategories)
            {
                var targets = gen.FindDeleteTargets(plans);
                if (targets.Count > 0)
                {
                    var names = targets.Select(t => t.DisplayName).Distinct().ToList();
                    if (!confirmDelete(names))
                    {
                        log("キャンセルされました。何も変更していません。");
                        return ExitCodes.Cancelled;
                    }
                    foreach (var t in targets) gen.Delete(t);
                }
            }

            if (plans.Count == 0)
            {
                log("出力対象のカテゴリーがありません。");
                return ExitCodes.Success;
            }

            foreach (var plan in plans)
            {
                var stats = gen.Write(plan);
                log($"[{plan.CategoryName}] ボックス {plan.Boxes.Count} 件 / 書き込み {stats.Written} / 変更なし {stats.Unchanged} / 削除 {stats.Removed}  -> {plan.Dir}");
            }
            log("完了しました。");
            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            log("エラー: " + ex.Message);
            return ExitCodes.Error;
        }
    }

    private static void LogDisabledReasons(AppConfig cfg, List<CategoryPlan> plans, Action<string> log)
    {
        void Check(string key, string name, bool enabled, string emptyReason)
        {
            if (enabled && plans.All(p => p.Key != key))
                log($"情報: 「{name}」は{emptyReason}ため出力しません。");
        }
        var c = cfg.Categories;
        Check("title", c.Title.CategoryName, c.Title.Enabled, "出力できる譜面がない");
        Check("difficulty", c.Difficulty.CategoryName, c.Difficulty.Enabled, "出力できる譜面がない");
        Check("status", c.Status.CategoryName, c.Status.Enabled, "出力できる譜面がない");
        Check("collection", c.Collection.CategoryName, c.Collection.Enabled, "コレクション(またはカスタムフォルダー)が無い");
        Check("custom", c.Custom.CategoryName, c.Custom.Enabled, "有効なカスタムフォルダーが無い");
    }
}

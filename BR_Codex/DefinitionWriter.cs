using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace BeatmapRespacer.Codex;

internal sealed class DefinitionWriter
{
    private static readonly string[] StatusNames = ["Ranked", "Qualified", "Loved", "Pending", "WIP", "Graveyard", "Unknown"];
    private static readonly int[] StatusIds = [1, 3, 4, 0, -1, -2, -4];
    private static readonly UTF8Encoding Utf8 = new(false);

    private sealed record Box(string Name, string Directory, List<Song> Songs, JsonNode? Style, JsonNode? FolderConfig = null, double? BandStar = null, string? SongSortOverride = null);

    public RunStats Generate(Configuration config, Library library)
    {
        ValidateOverlaySelections(config.Data.At("categories"));
        var stats = new RunStats();
        string output = config.ResolvedOutputPath;
        Directory.CreateDirectory(output);
        JsonNode cats = config.Data.At("categories") ?? new JsonObject();
        GenerateOne("title", cats.At("title"), config, library, stats);
        GenerateOne("difficulty", cats.At("difficulty"), config, library, stats);
        GenerateOne("status", cats.At("status"), config, library, stats);
        GenerateOne("collection", cats.At("collection"), config, library, stats);
        GenerateOne("custom", cats.At("custom"), config, library, stats);
        return stats;
    }

    private void GenerateOne(string key, JsonNode? settings, Configuration config, Library library, RunStats stats)
    {
        string category = settings.At("category_name").Text("osu!(" + key + ")");
        bool active = settings.At("enabled").Flag();
        List<Box> boxes = BuildBoxes(key, settings, library);
        if (key is "collection" or "custom" && boxes.Count == 0) active = false;
        if (!active)
        {
            if (config.Data.At("general", "delete_disabled_categories").Flag()) stats.Deleted += CleanupCategory(key, config, library);
            return;
        }

        string root = key == "title" && config.Data.At("general", "use_osu_taiko_folder_for_title").Flag()
            ? Path.GetFullPath(config.SongsPath)
            : Path.Combine(config.ResolvedOutputPath, "osuTaiko_" + Suffix(key));
        Directory.CreateDirectory(root);
        Save(Path.Combine(root, "category.def"), $"#TITLE:{category}\n", stats);
        Save(Path.Combine(root, "order.def"), string.Join("\n", boxes.Select(b => $"[BoxInfo]\nTITLE:{b.Name}")) + (boxes.Count == 0 ? "" : "\n"), stats);
        foreach (Box box in boxes)
        {
            string boxPath = Path.Combine(root, box.Directory);
            Directory.CreateDirectory(boxPath);
            WriteBox(Path.Combine(boxPath, "box.def"), box, key, config, stats);
            var sorted = OrderSongs(box.Songs, box.SongSortOverride ?? (settings.At("order", "song_sort") ?? settings.At("song_sort")).Text(key == "title" || key == "difficulty" ? "difficulty_asc" : "gojuon_asc"));
            string order = string.Join("\n", sorted.Select(song => "[SongInfo]\nPATH:" + Relative(boxPath, song.OsuPath))) + (sorted.Count == 0 ? "" : "\n");
            Save(Path.Combine(boxPath, "order.def"), order, stats);
            stats.Boxes++;
        }
        stats.Categories++;
    }

    private static List<Box> BuildBoxes(string key, JsonNode? cfg, Library library)
    {
        var boxes = new List<Box>();
        JsonNode? style = cfg.At("box_style");
        string boxSort = (cfg.At("order", "box_sort") ?? cfg.At("box_sort")).Text("gojuon_asc");
        if (key == "title")
        {
            var sets = Ordering.By(library.Sets, boxSort, s => boxSort.StartsWith("romaji") ? s.Title : (string.IsNullOrWhiteSpace(s.UnicodeTitle) ? s.Title : s.UnicodeTitle));
            foreach (SongSet set in sets) boxes.Add(new(set.UnicodeTitle.Length == 0 ? set.Title : set.UnicodeTitle, set.Folder, set.Songs, style));
        }
        else if (key == "difficulty")
        {
            var groups = library.Songs.GroupBy(s => Math.Max(0, (int)Math.Floor(s.Stars)));
            groups = boxSort.EndsWith("_desc", StringComparison.OrdinalIgnoreCase) ? groups.OrderByDescending(g => g.Key) : groups.OrderBy(g => g.Key);
            foreach (var group in groups)
            {
                string title = $"★{group.Key}.00～★{group.Key}.99";
                boxes.Add(new(title, "Star_" + group.Key.ToString("D2"), group.ToList(), style, BandStar: group.Key));
            }
        }
        else if (key == "status")
        {
            for (int i = 0; i < StatusIds.Length; i++)
            {
                List<Song> songs = i == StatusIds.Length - 1
                    ? library.Songs.Where(s => !StatusIds.Take(StatusIds.Length - 1).Contains(s.Status)).ToList()
                    : library.Songs.Where(s => s.Status == StatusIds[i]).ToList();
                if (songs.Count > 0) boxes.Add(new(StatusNames[i], "Status_" + StatusNames[i], songs, style));
            }
        }
        else if (key == "collection")
        {
            IEnumerable<SongCollection> collections = library.Collections.OrderBy(c => c.Order);
            if (boxSort.StartsWith("gojuon", StringComparison.OrdinalIgnoreCase) || boxSort.StartsWith("romaji", StringComparison.OrdinalIgnoreCase))
                collections = Ordering.By(collections, boxSort, c => c.Name);
            foreach (SongCollection collection in collections)
                boxes.Add(new(collection.Name, "Col_" + (collection.Order + 1).ToString("D2"), collection.Songs, style));
        }

        if (key != "custom")
            AppendCustomBoxes(boxes, cfg.ArrayAt("custom_folders"), library, style);
        else
            AppendCustomBoxes(boxes, cfg.ArrayAt("custom_folders"), library, null);
        return boxes;
    }

    private static void AppendCustomBoxes(List<Box> boxes, JsonArray folders, Library library, JsonNode? defaultStyle)
    {
        int i = 0;
        foreach (JsonNode? folder in folders)
        {
            if (folder is null) continue;
            i++;
            string name = folder.At("title").Text($"Custom {i}");
            double? min = folder.At("min_star") is null ? null : folder.At("min_star").Number();
            double? max = folder.At("max_star") is null ? null : folder.At("max_star").Number();
            List<Song> found = Search.Apply(library.Songs, folder.At("search_query").Text(), min, max);
            boxes.Add(new(name, "Custom_" + i.ToString("D2"), found, defaultStyle, folder,
                min.HasValue && max.HasValue ? (min.Value + max.Value) / 2 : null, folder.At("song_sort").Text()));
        }
    }

    private void WriteBox(string file, Box box, string category, Configuration app, RunStats stats)
    {
        JsonNode? s = box.Style;
        JsonNode? custom = box.FolderConfig;
        string title = box.Name;
        if (category == "title" && s.At("title_mode").Text("unicode_prefer").ToLowerInvariant() is "romaji" or "roman" or "title")
            title = box.Songs.FirstOrDefault()?.Title ?? title;

        string? genre = custom?.At("genre").Text() ?? s.At("genre_custom").Text();
        string genreMode = s.At("genre_mode").Text(category == "title" ? "source" : "none");
        if (genre == "" && genreMode == "source")
        {
            genre = string.Join("、", box.Songs.Select(x => x.Source).Where(x => x.Length > 0).Distinct());
            if (genre.Length == 0 && s.At("genre_source_fallback_to_title").Flag()) genre = title;
        }
        if (genre == "" && genreMode == "title") genre = title;
        if (genreMode == "none") genre = "";

        string? explanation = custom?.At("explanation").Text();
        if (string.IsNullOrWhiteSpace(explanation)) explanation = Explain(category, box, s);
        string colorMode = custom?.At("box_color_mode").Text() ?? s.At("box_color_mode").Text(category == "difficulty" ? "difficulty_color" : category == "status" ? "status" : "custom");
        string color = custom?.At("box_color_custom").Text() ?? s.At("box_color_custom").Text("#ff87c6");
        if (colorMode == "status") color = StatusColor(box.Songs.FirstOrDefault()?.Status ?? 99);
        if (colorMode == "ranked_status") color = StatusColor(box.Songs.FirstOrDefault()?.Status ?? 99);
        if (colorMode == "difficulty_color") color = DifficultyColor(box.BandStar ?? box.Songs.FirstOrDefault()?.Stars ?? 0);
        if (colorMode == "average_difficulty" && box.BandStar.HasValue) color = DifficultyColor(box.BandStar.Value);
        if (colorMode == "none") color = "";

        var lines = new List<string> { $"#TITLE:{title}" };
        Add(lines, "GENRE", genre);
        Add(lines, "EXPLANATION", explanation);
        Add(lines, "BOXCOLOR", color);
        string foreMode = Configuration.NormalizeColorMode(custom?.At("fore_color_mode").Text() ?? s.At("fore_color_mode").Text("auto"));
        string backMode = Configuration.NormalizeColorMode(custom?.At("back_color_mode").Text() ?? s.At("back_color_mode").Text("auto"));
        string foreOverlayPath = ResolveOverlayPath(custom ?? s, "fore_color_overlay_path");
        string backOverlayPath = ResolveOverlayPath(custom ?? s, "back_color_overlay_path");
        string fore = foreMode switch
        {
            "osu" => DifficultyForeColor(box.BandStar ?? box.Songs.FirstOrDefault()?.Stars ?? 0),
            "custom" => custom?.At("fore_color_custom").Text() ?? s.At("fore_color_custom").Text(),
            "box_color" => color,
            "borderless" => CompositeOverlay(color, foreOverlayPath),
            "none" => "",
            _ => AutoColor(color, true)
        };
        string back = backMode switch
        {
            "custom" => custom?.At("back_color_custom").Text() ?? s.At("back_color_custom").Text(),
            "box_color" => color,
            "borderless" => CompositeOverlay(color, backOverlayPath),
            "none" => "",
            _ => AutoColor(color, false)
        };
        Add(lines, "FORECOLOR", fore);
        Add(lines, "BACKCOLOR", back);
        bool decoration = custom?.At("use_bar_decoration").Flag() ?? s.At("use_bar_decoration").Flag();
        lines.Add("#USEBARDECORATION:" + decoration.ToString().ToLowerInvariant());

        foreach ((string configKey, string defKey) in new[] { ("box_focus_sound", "BOXFOCUSSOUND"), ("bg_image", "BGIMAGE"), ("bar_image", "BARIMAGE"), ("box_pop_image", "BOXPOPIMAGE"), ("diff_bg_image", "DIFFBGIMAGE") })
        {
            JsonNode? asset = custom?.At(configKey) ?? s.At(configKey);
            string mode = asset.At("mode").Text("none");
            string path = asset.At("path").Text();
            if (mode == "beatmap")
            {
                double target = app.TargetStars;
                Song? representative = box.Songs.OrderBy(x => Math.Abs(x.Stars - target)).FirstOrDefault();
                path = defKey == "BOXFOCUSSOUND" ? representative?.AudioPath ?? "" : representative?.BackgroundPath ?? "";
            }
            Add(lines, defKey, File.Exists(path) ? Relative(Path.GetDirectoryName(file)!, path) : "");
        }
        Save(file, string.Join("\n", lines) + "\n", stats);
    }

    private static string Explain(string category, Box b, JsonNode? style)
    {
        if (category == "difficulty") return $"★{b.BandStar ?? 0:0.00}～★{(b.BandStar ?? 0) + .99:0.00}の曲をあつめたよ！";
        if (category == "status") return $"osu!taikoの{b.Name}の曲をあつめたよ！";
        if (category == "collection") return $"osu!taikoの{b.Name}の曲をあつめたよ！";
        if (category != "title") return "";

        JsonNode? options = style.At("explanation");
        var lines = new List<string>();
        string artist = b.Songs.Select(x => options.At("artist_unicode_prefer").Flag(true) ? x.UnicodeArtist : x.Artist).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
        AddExplanationLine(lines, options.At("show_artist").Flag(true), artist);
        AddExplanationLine(lines, options.At("show_creator").Flag(true), b.Songs.Select(x => x.Mapper).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "");
        AddExplanationLine(lines, options.At("show_source").Flag(true), string.Join("、", b.Songs.Select(x => x.Source).Where(x => x.Length > 0).Distinct()));
        AddExplanationLine(lines, options.At("show_status").Flag(true), StatusName(b.Songs.FirstOrDefault()?.Status ?? -999));
        if (options.At("show_star_rating").Flag(true))
        {
            int limit = Math.Clamp(options.At("star_rating_max_chars").Integer(40), 8, 300);
            string ratings = string.Join(' ', b.Songs.OrderBy(x => x.Stars).Select(x => $"★{x.Stars:0.00}"));
            if (ratings.Length > 0) lines.Add(WrapStars(ratings, limit));
        }
        return string.Join("\n", lines);
    }

    private static void AddExplanationLine(List<string> lines, bool enabled, string value) { if (enabled && !string.IsNullOrWhiteSpace(value)) lines.Add(value); }

    private static string WrapStars(string ratings, int max)
    {
        var result = new StringBuilder(); int column = 0;
        foreach (string token in ratings.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (column > 0 && column + token.Length + 1 > max) { result.Append('\n'); column = 0; }
            else if (column > 0) { result.Append(' '); column++; }
            result.Append(token); column += token.Length;
        }
        return result.ToString();
    }

    private static List<Song> OrderSongs(List<Song> songs, string sort) => sort == "collection_order" ? songs : Ordering.By(songs, sort, s => s.UnicodeTitle + " " + s.Version, s => s.Stars).ToList();
    private static void Add(List<string> lines, string key, string? value) { if (!string.IsNullOrWhiteSpace(value)) lines.Add($"#{key}:{value.Replace("\r", " ").Replace("\n", "\\n")}"); }

    private static string Relative(string fromDirectory, string target)
    {
        try { return Path.GetRelativePath(fromDirectory, Path.GetFullPath(target)).Replace('\\', '/'); }
        catch { return target; }
    }

    private static string Suffix(string key) => key switch { "title" => "Title", "difficulty" => "Difficulty", "status" => "Status", "collection" => "Collection", _ => "Custom" };

    private static void Save(string path, string contents, RunStats stats)
    {
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        if (File.Exists(full) && File.ReadAllText(full, Encoding.UTF8) == contents) { stats.Unchanged++; return; }
        string temp = full + ".tmp";
        File.WriteAllText(temp, contents, Utf8);
        File.Move(temp, full, true);
        stats.Written++;
    }

    private static int CleanupCategory(string key, Configuration config, Library library)
    {
        int removed = 0;
        if (key == "title")
        {
            string songs = Path.GetFullPath(config.SongsPath);
            string oldOutput = Path.Combine(config.ResolvedOutputPath, "osuTaiko_Title");
            if (File.Exists(Path.Combine(oldOutput, "category.def")) && Directory.Exists(oldOutput)) { Directory.Delete(oldOutput, true); removed++; }
            if (File.Exists(Path.Combine(songs, "category.def")) && Directory.Exists(songs))
            {
                foreach (string file in new[] { "category.def", "order.def" }) if (TryDelete(Path.Combine(songs, file))) removed++;
                foreach (SongSet set in library.Sets)
                    foreach (string file in new[] { "box.def", "order.def" }) if (TryDelete(Path.Combine(songs, set.Folder, file))) removed++;
            }
            return removed;
        }
        string path = Path.Combine(config.ResolvedOutputPath, "osuTaiko_" + Suffix(key));
        if (!Directory.Exists(path) || !File.Exists(Path.Combine(path, "category.def"))) return 0;
        Directory.Delete(path, true);
        return 1;
    }

    private static bool TryDelete(string p) { try { if (!File.Exists(p)) return false; File.Delete(p); return true; } catch { return false; } }

    private static string StatusColor(int status) => status switch { 1 => "#B0FC65", 3 => "#64C9FB", 4 => "#FC65A9", 0 => "#FCD665", -1 => "#F69462", -2 => "#59666D", _ => "#FFFFFF" };
    private static string StatusName(int status) { int i = Array.IndexOf(StatusIds, status); return i < 0 ? "Unknown" : StatusNames[i]; }

    private static string CompositeOverlay(string boxColor, string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath)) throw new FileNotFoundException("フチなし色の計算に使うOverlay画像を選択してください。", imagePath);
        System.Drawing.Color background = ParseColor(boxColor, System.Drawing.Color.White);
        using var bitmap = new System.Drawing.Bitmap(imagePath);
        long red=0,green=0,blue=0,count=0;
        for(int y=0;y<bitmap.Height;y++) for(int x=0;x<bitmap.Width;x++)
        {
            System.Drawing.Color pixel=bitmap.GetPixel(x,y);
            if(pixel.A==0)continue;
            int alpha=pixel.A, inverse=255-alpha;
            red+=(pixel.R*alpha+background.R*inverse+127)/255;
            green+=(pixel.G*alpha+background.G*inverse+127)/255;
            blue+=(pixel.B*alpha+background.B*inverse+127)/255;
            count++;
        }
        if(count==0)throw new InvalidDataException("Overlay画像に表示ピクセルがありません。");
        return $"#{(int)Math.Round(red/(double)count):X2}{(int)Math.Round(green/(double)count):X2}{(int)Math.Round(blue/(double)count):X2}";
    }

    private static System.Drawing.Color ParseColor(string value, System.Drawing.Color fallback)
    {
        try
        {
            string hex=value.TrimStart('#');
            if(hex.Length!=6)return fallback;
            return System.Drawing.Color.FromArgb(Convert.ToInt32(hex[..2],16),Convert.ToInt32(hex.Substring(2,2),16),Convert.ToInt32(hex.Substring(4,2),16));
        }
        catch{return fallback;}
    }

    private static string ResolveOverlayPath(JsonNode? node, string primaryKey)
    {
        string path = node.At(primaryKey).Text().Trim();
        if (!string.IsNullOrEmpty(path)) return path;
        return node.At("overlay_image_path").Text().Trim();
    }

    private static void ValidateOverlaySelections(JsonNode? categories)
    {
        foreach((string key,_) in new[]{("title",0),("difficulty",0),("status",0),("collection",0),("custom",0)})
        {
            JsonNode? category=categories.At(key);
            if(!category.At("enabled").Flag())continue;
            JsonNode? style=category.At("box_style");
            RequireOverlay(style.At("fore_color_mode").Text(), ResolveOverlayPath(style, "fore_color_overlay_path"));
            RequireOverlay(style.At("back_color_mode").Text(), ResolveOverlayPath(style, "back_color_overlay_path"));
            foreach(JsonNode? folder in category.ArrayAt("custom_folders"))
            {
                RequireOverlay(folder.At("fore_color_mode").Text(), ResolveOverlayPath(folder, "fore_color_overlay_path"));
                RequireOverlay(folder.At("back_color_mode").Text(), ResolveOverlayPath(folder, "back_color_overlay_path"));
            }
        }
    }

    private static void RequireOverlay(string mode, string path)
    {
        if(Configuration.NormalizeColorMode(mode)=="borderless")
            if(string.IsNullOrWhiteSpace(path)||!File.Exists(path))throw new FileNotFoundException("「背景同化 / オーバーレイに馴染む色」または「フチなし」を使う設定ではOverlay画像の指定が必要です。",path);
    }

    private static readonly (double X, string Color)[] Spectrum =
    [ (0.1,"#4290FB"),(1.25,"#4FC0FF"),(2,"#4FFFD5"),(2.5,"#7CFF4F"),(3.3,"#F6F05C"),(4.2,"#FF8068"),(4.9,"#FF4E6F"),(5.8,"#C645B8"),(6.7,"#6563DE"),(7.7,"#18158E"),(9,"#000000") ];

    private static string DifficultyColor(double value)
    {
        if (value < .1) return "#AAAAAA";
        for (int i = 1; i < Spectrum.Length; i++) if (value <= Spectrum[i].X) return Mix(Spectrum[i - 1].Color, Spectrum[i].Color, (value - Spectrum[i - 1].X) / (Spectrum[i].X - Spectrum[i - 1].X));
        return "#000000";
    }

    private static string DifficultyForeColor(double value)
    {
        if (value < 6.5) return "#000000";
        if (value < 9) return "#F6F05C";
        (double x, string color)[] stops = [(9,"#F6F05C"),(9.9,"#FF8068"),(10.6,"#FF4E6F"),(11.5,"#C645B8"),(12.4,"#6563DE")];
        for (int i=1;i<stops.Length;i++) if(value<stops[i].x) return Mix(stops[i-1].color,stops[i].color,(value-stops[i-1].x)/(stops[i].x-stops[i-1].x));
        return "#6563DE";
    }

    private static string Mix(string a, string b, double t)
    {
        int[] x = [Convert.ToInt32(a[1..3],16), Convert.ToInt32(a[3..5],16), Convert.ToInt32(a[5..7],16)];
        int[] y = [Convert.ToInt32(b[1..3],16), Convert.ToInt32(b[3..5],16), Convert.ToInt32(b[5..7],16)];
        int[] z = x.Select((v,i) => (int)Math.Round(Math.Pow(Math.Pow(v/255d,2.2)*(1-t)+Math.Pow(y[i]/255d,2.2)*t,1/2.2)*255)).ToArray();
        return "#" + string.Concat(z.Select(v => v.ToString("X2", CultureInfo.InvariantCulture)));
    }

    private static string AutoColor(string box, bool foreground)
    {
        if (string.IsNullOrWhiteSpace(box)) return foreground ? "#FFFFFF" : "#620616";
        try
        {
            int r = Convert.ToInt32(box.Substring(1,2),16), g = Convert.ToInt32(box.Substring(3,2),16), b = Convert.ToInt32(box.Substring(5,2),16);
            double max = Math.Max(r, Math.Max(g,b))/255d, min = Math.Min(r, Math.Min(g,b))/255d, delta=max-min, h=0, l=(max+min)/2, sat=delta==0?0:delta/(1-Math.Abs(2*l-1));
            if(delta>0) h=max==r/255d?(((g-b)/255d)/delta)%6:max==g/255d?((b-r)/255d)/delta+2:((r-g)/255d)/delta+4;
            h*=60; if(h<0)h+=360; sat=foreground?1:sat; l=foreground?.97:(l>=.2?l-.2:l+.2);
            double c=(1-Math.Abs(2*l-1))*sat, x=c*(1-Math.Abs((h/60)%2-1)), m=l-c/2;
            (double rr,double gg,double bb)=h switch { <60=>(c,x,0d), <120=>(x,c,0d), <180=>(0d,c,x), <240=>(0d,x,c), <300=>(x,0d,c), _=>(c,0d,x) };
            return $"#{(int)((rr+m)*255):X2}{(int)((gg+m)*255):X2}{(int)((bb+m)*255):X2}";
        }
        catch { return foreground ? "#FFFFFF" : "#620616"; }
    }
}

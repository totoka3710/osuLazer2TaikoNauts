using System.Text.Json;
using System.Text.Json.Serialization;
using Realms;

namespace BeatmapRespacer.Codex;

internal sealed class LibraryReader
{
    private sealed class Manifest
    {
        [JsonPropertyName("beatmap_sets")] public Dictionary<string, ManifestSet> Sets { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
    private sealed class ManifestSet
    {
        [JsonPropertyName("folder_name")] public string Folder { get; set; } = "";
        [JsonPropertyName("files")] public Dictionary<string, string> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public Library Read(Configuration config)
    {
        string root = Path.GetFullPath(config.SongsPath);
        Manifest manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(Path.Combine(root, "manifest.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();

        string tempRoot = Path.Combine(Path.GetTempPath(), "BeatmapRespacer.Codex", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        string realmCopy = Path.Combine(tempRoot, "client.realm");
        try
        {
            using (var source = new FileStream(config.RealmPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var destination = new FileStream(realmCopy, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                source.CopyTo(destination);

            var library = new Library();
            using (var realm = Realm.GetInstance(new RealmConfiguration(realmCopy) { IsReadOnly = true, IsDynamic = true }))
                ReadRealm(realm, root, manifest, library);
            return library;
        }
        finally
        {
            try { Directory.Delete(tempRoot, true); } catch { }
        }
    }

    private static void ReadRealm(Realm realm, string root, Manifest manifest, Library output)
    {
        var byHash = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase);
        var setKeys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic realmSet in realm.DynamicApi.All("BeatmapSet"))
        {
            if (Bool(realmSet, "DeletePending")) continue;
            string setKey = Text(realmSet, "ID");
            string online = Text(realmSet, "OnlineID");
            setKeys[setKey] = setKey;
            if (!string.IsNullOrWhiteSpace(online)) setKeys[online] = setKey;

            int status = Int(realmSet, "Status");
            var filenames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (dynamic fileUse in realmSet.Files)
                {
                    dynamic? file = Related(fileUse, "File");
                    string name = Text(fileUse, "Filename");
                    string hash = Text(file, "Hash");
                    if (name.Length > 0 && hash.Length > 0) filenames[name.Replace('\\', '/')] = hash;
                }
            }
            catch { }

            try
            {
                foreach (dynamic beatmap in realmSet.Beatmaps)
                {
                    dynamic? ruleset = Related(beatmap, "Ruleset");
                    if (!Text(ruleset, "ShortName").Equals("taiko", StringComparison.OrdinalIgnoreCase)) continue;
                    if (Bool(beatmap, "Hidden")) continue;
                    dynamic? metadata = Related(beatmap, "Metadata");
                    dynamic? difficulty = Related(beatmap, "Difficulty");
                    dynamic? author = Related(metadata, "Author");
                    string hash = Text(beatmap, "Hash");
                    if (hash.Length == 0) continue;
                    var song = new Song
                    {
                        SetKey = setKey,
                        Title = Text(metadata, "Title"),
                        UnicodeTitle = Text(metadata, "TitleUnicode"),
                        Artist = Text(metadata, "Artist"),
                        UnicodeArtist = Text(metadata, "ArtistUnicode"),
                        Source = Text(metadata, "Source"),
                        Tags = Text(metadata, "Tags") + " " + UserTags(metadata),
                        Mapper = Text(author, "Username"),
                        Version = Text(beatmap, "DifficultyName"),
                        AudioReference = Text(metadata, "AudioFile"),
                        BackgroundReference = Text(metadata, "BackgroundFile"),
                        Status = status,
                        Stars = Double(beatmap, "StarRating"),
                        Bpm = Double(beatmap, "BPM"),
                        LengthMs = Double(beatmap, "Length"),
                        Od = Double(difficulty, "OverallDifficulty"),
                        OnlineId = Int(beatmap, "OnlineID")
                    };
                    byHash[hash] = song;
                }
            }
            catch { }
        }

        foreach ((string manifestKey, ManifestSet manifestSet) in manifest.Sets)
        {
            string folder = manifestSet.Folder;
            string folderPath = Path.GetFullPath(Path.Combine(root, folder));
            if (!folderPath.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            string realmKey = setKeys.GetValueOrDefault(manifestKey) ?? manifestKey;
            var set = new SongSet { Key = realmKey, Folder = folder };
            foreach ((string relName, string hash) in manifestSet.Files)
            {
                if (!relName.EndsWith(".osu", StringComparison.OrdinalIgnoreCase) || !byHash.TryGetValue(hash, out Song? template)) continue;
                string safeRel = relName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
                string osuPath = Path.Combine(folderPath, safeRel);
                string? audio = ResolveAsset(template.AudioReference, manifestSet, folderPath, [".mp3", ".ogg", ".wav", ".flac", ".m4a"]);
                string? image = ResolveAsset(template.BackgroundReference, manifestSet, folderPath, [".jpg", ".jpeg", ".png", ".bmp", ".webp"]);
                var song = CopyWithPaths(template, folder, relName, osuPath, audio ?? "", image ?? "");
                set.Songs.Add(song);
            }
            if (set.Songs.Count == 0) continue;
            set.Songs.Sort((a, b) => a.Stars.CompareTo(b.Stars));
            Song first = set.Songs[0];
            set.Title = first.Title;
            set.UnicodeTitle = first.UnicodeTitle;
            set.Artist = first.Artist;
            set.Status = first.Status;
            output.Sets.Add(set);
        }

        ReadCollections(realm, byHash, output);
    }

    private static Song CopyWithPaths(Song s, string folder, string osuRel, string osu, string audio, string bg) => new()
    {
        SetKey = s.SetKey, Folder = folder, OsuPath = osu, AudioPath = audio, BackgroundPath = bg,
        AudioReference = s.AudioReference, BackgroundReference = s.BackgroundReference,
        Title = s.Title, UnicodeTitle = s.UnicodeTitle, Artist = s.Artist, UnicodeArtist = s.UnicodeArtist,
        Source = s.Source, Tags = s.Tags, Mapper = s.Mapper, Version = s.Version, Status = s.Status,
        Stars = s.Stars, Bpm = s.Bpm, LengthMs = s.LengthMs, Od = s.Od, OnlineId = s.OnlineId
    };

    private static string? ResolveAsset(string reference, ManifestSet manifest, string folder, string[] extensions)
    {
        string normalized = reference.Replace('\\', '/').TrimStart('/');
        string? exact = manifest.Files.Keys.FirstOrDefault(k => k.Equals(normalized, StringComparison.OrdinalIgnoreCase)
            || k.EndsWith("/" + normalized, StringComparison.OrdinalIgnoreCase));
        IEnumerable<string> candidates = exact is null ? manifest.Files.Keys : [exact];
        foreach (string key in candidates)
        {
            if (!extensions.Contains(Path.GetExtension(key), StringComparer.OrdinalIgnoreCase)) continue;
            string candidate = Path.Combine(folder, key.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate)) return candidate;
        }
        if (!string.IsNullOrWhiteSpace(reference)) return null;
        foreach (string key in manifest.Files.Keys.Where(k => extensions.Contains(Path.GetExtension(k), StringComparer.OrdinalIgnoreCase)))
        {
            string candidate = Path.Combine(folder, key.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static void ReadCollections(Realm realm, Dictionary<string, Song> byHash, Library output)
    {
        try
        {
            int index = 0;
            foreach (dynamic collection in realm.DynamicApi.All("BeatmapCollection"))
            {
                string name = Text(collection, "Name");
                if (name.Length == 0) continue;
                var selected = new Dictionary<string, Song>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    foreach (dynamic item in collection.Beatmaps)
                    {
                        string hash = Text(item, "Hash");
                        if (byHash.TryGetValue(hash, out Song? song)) selected[hash] = song;
                    }
                }
                catch { }
                output.Collections.Add(new SongCollection(name, index++, selected.Values.ToList()));
            }
        }
        catch { }
    }

    private static string UserTags(dynamic obj)
    {
        try { return string.Join(' ', ((IEnumerable<dynamic>)obj.UserTags).Select(x => (string)x)); } catch { return ""; }
    }

    private static dynamic? Related(dynamic? obj, string property)
    {
        if (obj is null) return null;
        try
        {
            RealmValue value = obj.DynamicApi.Get<RealmValue>(property);
            return value.Type == RealmValueType.Object ? value.AsIRealmObject() : null;
        }
        catch { return null; }
    }

    private static RealmValue Value(dynamic? obj, string property)
    {
        if (obj is null) return RealmValue.Null;
        try { return obj.DynamicApi.Get<RealmValue>(property); } catch { return RealmValue.Null; }
    }

    private static string Text(dynamic? obj, string property)
    {
        RealmValue v = Value(obj, property);
        return v.Type switch
        {
            RealmValueType.String => v.AsString(),
            RealmValueType.Int => v.AsInt64().ToString(),
            RealmValueType.Guid => v.AsGuid().ToString("D"),
            RealmValueType.Null => "",
            _ => v.ToString() ?? ""
        };
    }

    private static int Int(dynamic? obj, string property) => (int)Double(obj, property);
    private static double Double(dynamic? obj, string property)
    {
        RealmValue v = Value(obj, property);
        try { return v.Type switch { RealmValueType.Int => v.AsInt64(), RealmValueType.Double => v.AsDouble(), RealmValueType.Float => v.AsFloat(), _ => 0 }; }
        catch { return 0; }
    }
    private static bool Bool(dynamic? obj, string property)
    {
        try { RealmValue v = Value(obj, property); return v.Type == RealmValueType.Bool && v.AsBool(); } catch { return false; }
    }
}

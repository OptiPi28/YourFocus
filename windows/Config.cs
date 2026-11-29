using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace FokusZeit
{
    public class Config
    {
        public int Minutes { get; set; } = 25;
        public bool Reopen { get; set; } = true;
        public bool Block { get; set; } = true;
        public List<string> Selected { get; set; } = new();

        static string Dir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "YourFocus");
        static string FilePath => Path.Combine(Dir, "config.json");

        public static Config Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config();
            }
            catch { }
            return new Config();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this,
                    new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }
    }
}

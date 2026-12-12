using System.Reflection;
using System.Text.Json;
using Tptre4.Models;

namespace Tptre4.Services
{
    public static class ScenarioService
    {
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        public static List<Option> OptionsTeleport { get; } = LoadOptionsFromJson("options-teleport.json");
        public static List<Option> OptionsBuscaSt1 { get; } = LoadOptionsFromJson("options-busca-st1.json");
        public static List<Option> OptionsBuscaSt2 { get; } = LoadOptionsFromJson("options-busca-st2.json");
        public static List<Option> OptionsBuscaSt3 { get; } = LoadOptionsFromJson("options-busca-st3.json");
        public static List<Option> OptionsBuscaSt4 { get; } = LoadOptionsFromJson("options-busca-st4.json");
        public static List<Option> OptionsBuscaSt5 { get; } = LoadOptionsFromJson("options-busca-st5.json");

        private static List<Option> LoadOptionsFromJson(string fileName)
        {
            string json = ReadEmbeddedResource(fileName);
            List<JsonOption> items = JsonSerializer.Deserialize<List<JsonOption>>(json, SerializerOptions);

            List<Option> list = [with(items?.Count ?? 0)];
            if (items != null)
            {
                foreach (JsonOption item in items)
                {
                    list.Add(new Option(item.Label ?? string.Empty, item.Values));
                }
            }
            return list;
        }

        private static string ReadEmbeddedResource(string fileName)
        {
            var assembly = Assembly.GetExecutingAssembly();
            string resourceName = $"Tptre4.Data.{fileName}";
            using Stream stream = assembly.GetManifestResourceStream(resourceName) ?? throw new FileNotFoundException($"Embedded resource not found: {resourceName}");
            using StreamReader reader = new(stream);
            return reader.ReadToEnd();
        }

        private sealed class JsonOption
        {
            public string Label { get; set; }
            public string Values { get; set; }
        }
    }
}

using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;

namespace Lupusec2Mqtt.Homeassistant
{
    public class HomeassistantConfigurationProvider
        : ConfigurationProvider
    {
        public HomeassistantConfigurationProvider(string path)
        {
            using var stream = File.OpenText(path);
            using var reader = new JsonTextReader(stream)
            {
                DateParseHandling = DateParseHandling.None
            };

            var root = JObject.Load(
                reader,
                new JsonLoadSettings
                {
                    DuplicatePropertyNameHandling =
                        DuplicatePropertyNameHandling.Error
                });

            if (reader.Read())
            {
                throw new FormatException(
                    "Unexpected content after configuration JSON.");
            }

            var values = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);

            Flatten(root, null, values);
            Data = values;
        }

        // Support both nested JSON and legacy colon-delimited keys.
        private static void Flatten(
            JToken token,
            string prefix,
            IDictionary<string, string> values)
        {
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    var key = string.IsNullOrEmpty(prefix)
                        ? property.Name
                        : $"{prefix}:{property.Name}";

                    Flatten(property.Value, key, values);
                }

                return;
            }

            if (token is JArray array)
            {
                for (var index = 0; index < array.Count; index++)
                {
                    Flatten(array[index], $"{prefix}:{index}", values);
                }

                return;
            }

            if (values.ContainsKey(prefix))
            {
                throw new FormatException(
                    $"Duplicate configuration key: {prefix}");
            }

            values.Add(
                prefix,
                token.Type == JTokenType.Null
                    ? null
                    : token is JValue value
                        ? value.ToString(
                            System.Globalization.CultureInfo.InvariantCulture)
                        : token.ToString(Formatting.None));
        }
    }
}

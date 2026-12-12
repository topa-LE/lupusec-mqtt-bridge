using Lupusec2Mqtt.Lupusec.Dtos;
using Newtonsoft.Json;

var fixtures = new Dictionary<string, object>
{
    ["deviceListGet"] = new SensorList(),
    ["deviceGet"] = new SensorList(),
    ["recordListGet"] = new RecordList(),
    ["deviceListPSSGet"] = new PowerSwitchList(),
    ["panelCondGet"] = new PanelCondition()
};

foreach (var entry in fixtures)
{
    var json = JsonConvert.SerializeObject(
        entry.Value, Formatting.Indented);

    var restored = JsonConvert.DeserializeObject(
        json, entry.Value.GetType());

    if (restored == null)
        throw new InvalidOperationException(entry.Key);

    var path = Path.Combine(
        "/work/generated", entry.Key + ".json");

    File.WriteAllText(path, json + Environment.NewLine);
    Console.WriteLine("[PASS] " + entry.Key);
}

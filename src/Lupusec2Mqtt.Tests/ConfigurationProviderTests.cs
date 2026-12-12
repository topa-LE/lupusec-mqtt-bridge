using Lupusec2Mqtt.Homeassistant;
using Newtonsoft.Json;
using System;
using System.IO;
using Xunit;

namespace Lupusec2Mqtt.Tests
{
    public class ConfigurationProviderTests
    {
        private static HomeassistantConfigurationProvider Load(
            string json)
        {
            var path = Path.GetTempFileName();

            try
            {
                File.WriteAllText(path, json);
                return new HomeassistantConfigurationProvider(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string? Get(
            HomeassistantConfigurationProvider provider,
            string key)
        {
            Assert.True(provider.TryGet(key, out var value));
            return value;
        }

        [Theory]
        [InlineData(
            "{\"Lupusec\":{\"Url\":\"https://panel.test\"}}")]
        [InlineData(
            "{\"Lupusec:Url\":\"https://panel.test\"}")]
        public void SupportsBothConfigurationFormats(string json)
        {
            var provider = Load(json);

            Assert.Equal(
                "https://panel.test",
                Get(provider, "Lupusec:Url"));
        }

        [Fact]
        public void PreservesSecuritySettings()
        {
            var provider = Load(
                "{\"Mqtt\":{\"ReadOnly\":true}," +
                "\"DiagnosticsEnabled\":false," +
                "\"PollFrequencyInSeconds\":30}");

            Assert.True(bool.TryParse(
                Get(provider, "Mqtt:ReadOnly"),
                out var readOnly));
            Assert.True(readOnly);

            Assert.True(bool.TryParse(
                Get(provider, "DiagnosticsEnabled"),
                out var diagnosticsEnabled));
            Assert.False(diagnosticsEnabled);

            Assert.Equal(
                "30",
                Get(provider, "PollFrequencyInSeconds"));
        }

        [Fact]
        public void PreservesCredentialsExactly()
        {
            var provider = Load(
                "{\"Mqtt\":{\"Login\":\"test-user\"," +
                "\"Password\":\"a:b c!#123\"}}");

            Assert.Equal(
                "test-user",
                Get(provider, "Mqtt:Login"));

            Assert.Equal(
                "a:b c!#123",
                Get(provider, "Mqtt:Password"));
        }

        [Fact]
        public void SupportsDeeplyNestedConfiguration()
        {
            var provider = Load(
                "{\"Serilog\":{\"MinimumLevel\":" +
                "{\"Default\":\"Information\"}}}");

            Assert.Equal(
                "Information",
                Get(provider, "Serilog:MinimumLevel:Default"));
        }

        [Fact]
        public void RejectsConflictingConfigurationKeys()
        {
            Assert.Throws<FormatException>(() => Load(
                "{\"Mqtt\":{\"ReadOnly\":true}," +
                "\"mqtt:readonly\":false}"));
        }

        [Fact]
        public void RejectsDuplicateJsonProperties()
        {
            Assert.Throws<JsonReaderException>(() => Load(
                "{\"DiagnosticsEnabled\":false," +
                "\"DiagnosticsEnabled\":true}"));
        }

        [Fact]
        public void SupportsArrays()
        {
            var provider = Load(
                "{\"Example\":[\"first\",\"second\"]}");

            Assert.Equal("first", Get(provider, "Example:0"));
            Assert.Equal("second", Get(provider, "Example:1"));
        }

        [Fact]
        public void SupportsNullValues()
        {
            var provider = Load("{\"Example\":null}");

            Assert.Null(Get(provider, "Example"));
        }

        [Theory]
        [InlineData("2026-12-12T12:30:00Z")]
        [InlineData("2026-12-12T12:30:00+01:00")]
        [InlineData("2026-12-12")]
        public void PreservesDateLikeCredentials(string password)
        {
            var json = JsonConvert.SerializeObject(new
            {
                Mqtt = new { Password = password }
            });

            Assert.Equal(
                password,
                Get(Load(json), "Mqtt:Password"));
        }

        [Fact]
        public void RejectsTrailingJsonContent()
        {
            Assert.ThrowsAny<Exception>(() =>
                Load("{\"Example\":true}{\"Example\":false}"));
        }

    }
}

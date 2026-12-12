using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using Xunit;

namespace Lupusec2Mqtt.Tests
{
    public class ConfigurationValidatorTests
    {
        private static IConfiguration Create(
            string? key = null,
            string? value = null)
        {
            var settings = new Dictionary<string, string?>
            {
                ["Lupusec:Url"] = "https://panel.test",
                ["Lupusec:Login"] = "test-user",
                ["Lupusec:Password"] = "test-password",
                ["Mqtt:Server"] = "broker.test",
                ["Mqtt:Port"] = "1883",
                ["PollFrequencyInSeconds"] = "30"
            };

            if (key != null)
            {
                settings[key] = value;
            }

            return new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();
        }

        [Fact]
        public void AcceptsValidConfiguration()
        {
            ConfigurationValidator.Validate(Create());
        }

        [Theory]
        [InlineData("Lupusec:Url", null)]
        [InlineData("Lupusec:Url", "invalid-url")]
        [InlineData("Lupusec:Url", "http://panel.test")]
        [InlineData("Lupusec:Login", "")]
        [InlineData("Lupusec:Password", "")]
        [InlineData("Mqtt:Server", "")]
        [InlineData("Mqtt:Port", "0")]
        [InlineData("Mqtt:Port", "65536")]
        [InlineData("Mqtt:Port", "invalid")]
        [InlineData("PollFrequencyInSeconds", "0")]
        [InlineData("PollFrequencyInSeconds", "-1")]
        [InlineData("PollFrequencyInSeconds", "invalid")]
        public void RejectsInvalidConfiguration(
            string key, string? value)
        {
            var exception =
                Assert.Throws<InvalidOperationException>(
                    () => ConfigurationValidator.Validate(
                        Create(key, value)));

            Assert.Contains(key, exception.Message);
            Assert.DoesNotContain(
                "test-password", exception.Message);
        }

        [Fact]
        public void AcceptsDefaultPortAndPollInterval()
        {
            var settings = new Dictionary<string, string?>
            {
                ["Lupusec:Url"] = "https://panel.test",
                ["Lupusec:Login"] = "test-user",
                ["Lupusec:Password"] = "test-password",
                ["Mqtt:Server"] = "broker.test"
            };

            ConfigurationValidator.Validate(
                new ConfigurationBuilder()
                    .AddInMemoryCollection(settings)
                    .Build());
        }
    }
}

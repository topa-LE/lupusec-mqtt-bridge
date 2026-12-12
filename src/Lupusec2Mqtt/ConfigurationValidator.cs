using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace Lupusec2Mqtt
{
    public static class ConfigurationValidator
    {
        public static void Validate(IConfiguration configuration)
        {
            var errors = new List<string>();

            var mockMode = configuration.GetValue(
                "Lupusec:MockMode", false);

            var url = configuration["Lupusec:Url"];

            if (string.IsNullOrWhiteSpace(url))
            {
                errors.Add("Lupusec:Url is required.");
            }
            else if (!Uri.TryCreate(
                url, UriKind.Absolute, out var panelUri)
                || string.IsNullOrWhiteSpace(panelUri.Host)
                || (panelUri.Scheme != Uri.UriSchemeHttps
                    && !(mockMode &&
                        panelUri.Scheme == Uri.UriSchemeHttp)))
            {
                errors.Add(
                    "Lupusec:Url must be a valid HTTPS URL.");
            }

            if (!mockMode)
            {
                Require(configuration, "Lupusec:Login", errors);
                Require(configuration, "Lupusec:Password", errors);
            }

            Require(configuration, "Mqtt:Server", errors);

            ValidateInteger(
                configuration, "Mqtt:Port",
                1883, 1, 65535, errors);

            ValidateInteger(
                configuration, "PollFrequencyInSeconds",
                30, 1, int.MaxValue, errors);

            if (errors.Count > 0)
            {
                throw new InvalidOperationException(
                    "Invalid bridge configuration: "
                    + string.Join(" ", errors));
            }
        }

        private static void Require(
            IConfiguration configuration,
            string key,
            ICollection<string> errors)
        {
            if (string.IsNullOrWhiteSpace(configuration[key]))
            {
                errors.Add($"{key} is required.");
            }
        }

        private static void ValidateInteger(
            IConfiguration configuration,
            string key,
            int defaultValue,
            int minimum,
            int maximum,
            ICollection<string> errors)
        {
            var raw = configuration[key];
            var value = defaultValue;

            if ((raw != null && !int.TryParse(
                    raw,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out value))
                || value < minimum
                || value > maximum)
            {
                errors.Add(
                    $"{key} must be an integer between "
                    + $"{minimum} and {maximum}.");
            }
        }
    }
}

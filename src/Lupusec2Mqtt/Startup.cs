using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Lupusec2Mqtt.Lupusec;
using Lupusec2Mqtt.Mqtt;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Polly;
using Serilog.Core;
using Serilog;
using Lupusec2Mqtt.Mqtt.Homeassistant.Model;
using Lupusec2Mqtt.Diagnostics;

namespace Lupusec2Mqtt
{
    public class Startup
    {
        public readonly IConfiguration Configuration;

        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        private HttpClientHandler CreatePanelHttpHandler()
        {
            var panelUri = new Uri(Configuration["Lupusec:Url"]);

            if (panelUri.Scheme != Uri.UriSchemeHttps &&
                !Configuration.GetValue<bool>("Lupusec:MockMode"))
            {
                throw new InvalidOperationException(
                    "HTTPS is required for the LUPUSEC panel.");
            }

            var fingerprint = Configuration["Lupusec:CertificateSha256"];
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false
            };

            if (string.IsNullOrWhiteSpace(fingerprint))
            {
                return handler;
            }

            if (panelUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    "Certificate pinning requires HTTPS.");
            }

            fingerprint = fingerprint.Replace(":", "").Trim();

            if (fingerprint.Length != 64 ||
                !fingerprint.All(Uri.IsHexDigit))
            {
                throw new InvalidOperationException(
                    "CertificateSha256 must contain 64 hexadecimal digits.");
            }

            var expectedHash = Convert.FromHexString(fingerprint);

            handler.ServerCertificateCustomValidationCallback =
                (request, certificate, chain, errors) =>
                {
                    if (certificate == null ||
                        request.RequestUri == null ||
                        request.RequestUri.Scheme != Uri.UriSchemeHttps ||
                        !string.Equals(
                            request.RequestUri.Host,
                            panelUri.Host,
                            StringComparison.OrdinalIgnoreCase) ||
                        request.RequestUri.Port != panelUri.Port)
                    {
                        return false;
                    }

                    var now = DateTime.UtcNow;

                    if (now < certificate.NotBefore.ToUniversalTime() ||
                        now > certificate.NotAfter.ToUniversalTime())
                    {
                        return false;
                    }

                    var actualHash = certificate.GetCertHash(
                        HashAlgorithmName.SHA256);

                    var matches = CryptographicOperations.FixedTimeEquals(
                        expectedHash, actualHash);

                    if (!matches)
                    {
                        Console.Error.WriteLine(
                            "[SECURITY] TLS certificate rejected: SHA-256 pin mismatch.");
                    }

                    return matches;
                };

            return handler;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            ConfigurationValidator.Validate(Configuration);

            services.AddSingleton<IMqttService, MqttService>();
            services.AddHostedService<MainLoop>();

            services.Scan(scan =>
                scan.FromApplicationDependencies()
                    .AddClasses(classes => classes.AssignableTo<IDeviceFactory>())
                    .AsImplementedInterfaces()
                    .WithTransientLifetime()
            );

            services.AddHttpClient<LupusecTokenHandler>(client =>
            {
                client.BaseAddress = new Uri(Configuration["Lupusec:Url"]);
                client.DefaultRequestHeaders.Accept.Clear();
                client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                Convert.ToBase64String(Encoding.ASCII.GetBytes($"{Configuration["Lupusec:Login"]}:{Configuration["Lupusec:Password"]}")));
            })
            .ConfigurePrimaryHttpMessageHandler(x => CreatePanelHttpHandler())
            .AddTransientHttpErrorPolicy(c =>
            {
                return c.WaitAndRetryAsync(new[]
                {
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(5),
                    TimeSpan.FromSeconds(10)
                },
                (ex, timespan) => LupusecTokenHandler.ResetToken());
            });

            // Retries the whole request (including token re-authentication via LupusecTokenHandler)
            // when the panel still answers 401, or 200 with an HTML login page instead of JSON, after
            // a stale/expired session - LupusecTokenHandler only retries once internally, which is not
            // always enough right after long inactivity - see GitHub issue #102.
            var unauthorizedRetryPolicy = Policy<HttpResponseMessage>
                .Handle<HttpRequestException>()
                .OrResult(r => r.StatusCode == System.Net.HttpStatusCode.Unauthorized
                    || r.Content?.Headers.ContentType?.MediaType == "text/html")
                .WaitAndRetryAsync(new[]
                {
                    TimeSpan.FromMilliseconds(200),
                    TimeSpan.FromSeconds(1),
                    TimeSpan.FromSeconds(2)
                });

            if (Configuration.GetValue<bool>("Lupusec:MockMode"))
            {
                services.AddHttpClient<ILupusecService, MockLupusecService>(client =>
                {
                    client.BaseAddress = new Uri(Configuration["Lupusec:Url"]);
                    client.DefaultRequestHeaders.Accept.Clear();
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{Configuration["Lupusec:Login"]}:{Configuration["Lupusec:Password"]}")));
                })
                .ConfigurePrimaryHttpMessageHandler(x => CreatePanelHttpHandler())
                .AddPolicyHandler(unauthorizedRetryPolicy)
                .AddHttpMessageHandler<LupusecTokenHandler>();
            }
            else
            {
                services.AddHttpClient<ILupusecService, LupusecService>(client =>
                {
                    client.BaseAddress = new Uri(Configuration["Lupusec:Url"]);
                    client.DefaultRequestHeaders.Accept.Clear();
                    client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(Encoding.ASCII.GetBytes($"{Configuration["Lupusec:Login"]}:{Configuration["Lupusec:Password"]}")));
                })
                .ConfigurePrimaryHttpMessageHandler(x => CreatePanelHttpHandler())
                .AddPolicyHandler(unauthorizedRetryPolicy)
                .AddHttpMessageHandler<LupusecTokenHandler>();
            }

            services.AddSingleton<LupusecCache>();
            services.AddScoped<DiagnosticsFileService>();
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }

            app.UseRouting();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGet("/", async context =>
                {
                    if (!Configuration.GetValue("DiagnosticsEnabled", false))
                    {
                        context.Response.StatusCode = StatusCodes.Status404NotFound;
                        return;
                    }

                    var diagnosticsFileService = context.RequestServices.GetRequiredService<DiagnosticsFileService>();
                    var stream = await diagnosticsFileService.GenerateDiagnosticsFileAsync();
                    context.Response.Headers.Append("Content-Disposition", "attachment; filename=diagnostics.zip");
                    context.Response.Headers.Append("Content-Type", "application/zip");
                    await stream.CopyToAsync(context.Response.Body);
                });
            });
        }
    }
}

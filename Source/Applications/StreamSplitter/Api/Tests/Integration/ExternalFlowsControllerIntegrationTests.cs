//******************************************************************************************************
//  ExternalFlowsControllerIntegrationTests.cs - Gbtc
//
//  Copyright © 2026, Grid Protection Alliance.  All Rights Reserved.
//
//  Licensed to the Grid Protection Alliance (GPA) under one or more contributor license agreements. See
//  the NOTICE file distributed with this work for additional information regarding copyright ownership.
//  The GPA licenses this file to you under the Eclipse Public License -v 1.0 (the "License"); you may
//  not use this file except in compliance with the License. You may obtain a copy of the License at:
//
//      http://www.opensource.org/licenses/eclipse-1.0.php
//
//  Unless agreed to in writing, the subject software distributed under the License is distributed on an
//  "AS-IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied. Refer to the
//  License for the specific language governing permissions and limitations.
//
//  Code Modification History:
//  ----------------------------------------------------------------------------------------------------
//  12/16/2026 - Helmar Santos Faria
//       Generated original version of source code (Story 4.4.4 - external flows monitoring endpoint).
//
//******************************************************************************************************

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Http;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using StreamSplitter.Api.Models;
using Xunit;

namespace StreamSplitter.Api.Tests.Integration
{
    // ServiceHost publishes itself through the static ServiceHost.Current, so every test class that
    // creates a ServiceHost must run in the same (sequential) collection.
    [Collection("ServiceHost")]
    public class ExternalFlowsControllerIntegrationTests : IDisposable
    {
        #region [ Members ]

        private const string FlowsUrl = "http://localhost/api/externo/fluxos";

        private readonly ServiceHost m_host;
        private readonly HttpClient m_client;

        #endregion

        #region [ Constructors ]

        public ExternalFlowsControllerIntegrationTests()
        {
            m_host = new ServiceHost();

            HttpConfiguration configuration = new HttpConfiguration();
            configuration.MapHttpAttributeRoutes();
            configuration.Formatters.JsonFormatter.SerializerSettings.Converters.Add(new StringEnumConverter());
            configuration.Formatters.Remove(configuration.Formatters.XmlFormatter);

            m_client = new HttpClient(new HttpServer(configuration));
        }

        #endregion

        #region [ Methods ]

        // The ServiceHost only loads its configuration through the full service-start lifecycle, so the
        // tests seed it directly (same technique as ServiceHostConcurrencyIntegrationTests).
        private ProxyConnectionCollection SeedConfiguration(params string[] connectionStrings)
        {
            ProxyConnectionCollection collection = new ProxyConnectionCollection();

            foreach (string connectionString in connectionStrings)
                collection.Add(new ProxyConnection { ConnectionString = connectionString });

            typeof(ServiceHost)
                .GetField("m_currentConfiguration", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(m_host, collection);

            return collection;
        }

        private static string Flow(string name, string sourceSettings)
        {
            return $"name={name};enabled=false;sourceSettings={{{sourceSettings}}};proxySettings={{protocol=Tcp;port=4713}}";
        }

        private static void SetCurrentServiceHost(ServiceHost host)
        {
            typeof(ServiceHost)
                .GetProperty("Current", BindingFlags.NonPublic | BindingFlags.Static)
                .SetValue(null, host);
        }

        // Dates are kept as text so the tests can assert the exact format sent on the wire
        private static JObject ParseJson(string json)
        {
            using (JsonTextReader reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None })
                return JObject.Load(reader);
        }

        private async Task<JObject> GetFlowsAsync()
        {
            HttpResponseMessage response = await m_client.GetAsync(FlowsUrl);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            return ParseJson(await response.Content.ReadAsStringAsync());
        }

        // Scenarios 1, 2, 3a, 3b and contract (RN02, RN07)

        [Fact]
        public async Task GetFlows_WithTcpAndUdpFlows_ReturnsContractFieldsAndOmitsInapplicableOnes()
        {
            SeedConfiguration(
                Flow("Flow-TCP", "transportProtocol=Tcp;server=10.0.0.1:4712,10.0.0.2:4712;accessID=1234"),
                Flow("Flow-UDP", "transportProtocol=Udp;localport=4713;accessID=5678"));

            JObject body = await GetFlowsAsync();

            JArray flows = (JArray)body["fluxos"];
            Assert.Equal(2, flows.Count);

            JObject tcp = flows.Cast<JObject>().Single(flow => (int)flow["idcode"] == 1234);
            Assert.Equal("TCP", (string)tcp["tipoConexao"]);
            Assert.Equal(4712, (int)tcp["porta"]);
            Assert.Equal(new[] { "10.0.0.1:4712", "10.0.0.2:4712" }, tcp["server"].Select(token => (string)token));
            Assert.Null(tcp.Property("localPort"));
            Assert.Equal(new[] { "idcode", "status", "tipoConexao", "porta", "server" }, tcp.Properties().Select(property => property.Name));

            JObject udp = flows.Cast<JObject>().Single(flow => (int)flow["idcode"] == 5678);
            Assert.Equal("UDP", (string)udp["tipoConexao"]);
            Assert.Equal(4713, (int)udp["porta"]);
            Assert.Equal(4713, (int)udp["localPort"]);
            Assert.Null(udp.Property("server"));
            Assert.Equal(new[] { "idcode", "status", "tipoConexao", "porta", "localPort" }, udp.Properties().Select(property => property.Name));
        }

        [Fact]
        public async Task GetFlows_Envelope_HasUtcTimestampAndExactlyTheTwoContractProperties()
        {
            SeedConfiguration(Flow("Flow-TCP", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"));

            JObject body = await GetFlowsAsync();

            Assert.Equal(new[] { "geradoEm", "fluxos" }, body.Properties().Select(property => property.Name));
            string generatedAt = (string)body["geradoEm"];
            Assert.EndsWith("Z", generatedAt);
        }

        // Scenario 4 (status passed through as the Stream Splitter reports it)

        [Fact]
        public async Task GetFlows_ForFlowWithoutLiveProxy_ReturnsTheStatusReportedByTheSplitterAsString()
        {
            SeedConfiguration(Flow("Flow-TCP", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"));

            JObject body = await GetFlowsAsync();

            Assert.Equal("Disabled", (string)body["fluxos"][0]["status"]);
        }

        // Scenario 7 (fresh snapshot on every call, no cache)

        [Fact]
        public async Task GetFlows_AfterConfigurationChanges_ReflectsTheCurrentStateOnTheNextCall()
        {
            ProxyConnectionCollection configuration = SeedConfiguration(
                Flow("Flow-1", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"));

            JObject first = await GetFlowsAsync();

            configuration.Add(new ProxyConnection { ConnectionString = Flow("Flow-2", "transportProtocol=Udp;localport=4713;accessID=2") });

            JObject second = await GetFlowsAsync();

            Assert.Single((JArray)first["fluxos"]);
            Assert.Equal(2, ((JArray)second["fluxos"]).Count);
        }

        [Fact]
        public async Task GetFlows_WithCorrelationIdHeader_StillReturnsOk()
        {
            SeedConfiguration();

            HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, FlowsUrl);
            request.Headers.Add("X-Correlation-Id", "abc\tdef");

            HttpResponseMessage response = await m_client.SendAsync(request);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task GetFlows_Response_ForbidsCaching()
        {
            SeedConfiguration();

            HttpResponseMessage response = await m_client.GetAsync(FlowsUrl);

            Assert.True(response.Headers.CacheControl.NoStore);
            Assert.True(response.Headers.CacheControl.NoCache);
        }

        // Scenario 8 (no flows)

        [Fact]
        public async Task GetFlows_WhenConfigurationHasNoConnections_ReturnsOkWithEmptyFlowList()
        {
            SeedConfiguration();

            JObject body = await GetFlowsAsync();

            Assert.Empty((JArray)body["fluxos"]);
        }

        // Scenario 9 (malformed flow does not hide the others)

        [Fact]
        public async Task GetFlows_WithMalformedFlow_ReturnsTheOtherFlowsAndNullFieldsForTheBrokenOne()
        {
            SeedConfiguration(
                Flow("Flow-OK", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"),
                "name=Flow-Broken;enabled=false");

            JObject body = await GetFlowsAsync();

            JArray flows = (JArray)body["fluxos"];
            Assert.Equal(2, flows.Count);

            JObject healthy = flows.Cast<JObject>().Single(flow => flow["idcode"].Type == JTokenType.Integer);
            Assert.Equal(1, (int)healthy["idcode"]);
            Assert.Equal("TCP", (string)healthy["tipoConexao"]);

            JObject broken = flows.Cast<JObject>().Single(flow => flow["idcode"].Type == JTokenType.Null);
            Assert.Equal(JTokenType.Null, broken["tipoConexao"].Type);
            Assert.Equal(JTokenType.Null, broken["porta"].Type);
            Assert.Equal("Disabled", (string)broken["status"]);
            Assert.Null(broken.Property("server"));
            Assert.Null(broken.Property("localPort"));
        }

        // 503 (configuration not loaded)

        [Fact]
        public async Task GetFlows_WhenConfigurationIsNotLoaded_Returns503WithGenericBody()
        {
            // m_currentConfiguration is still null: the host exists but has not loaded anything.
            HttpResponseMessage response = await m_client.GetAsync(FlowsUrl);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);

            JObject body = ParseJson(await response.Content.ReadAsStringAsync());
            Assert.Equal(503, (int)body["status"]);
            Assert.Equal("Service Unavailable", (string)body["title"]);
            Assert.Equal("The service configuration has not been loaded yet.", (string)body["detail"]);
        }

        [Fact]
        public async Task GetFlows_WhenThereIsNoServiceHost_Returns503()
        {
            SetCurrentServiceHost(null);

            HttpResponseMessage response = await m_client.GetAsync(FlowsUrl);

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }

        // Scenario 6 (read-only endpoint)

        [Theory]
        [InlineData("POST")]
        [InlineData("PUT")]
        [InlineData("PATCH")]
        [InlineData("DELETE")]
        public async Task Flows_WithAnyMethodOtherThanGet_Returns405(string method)
        {
            SeedConfiguration(Flow("Flow-TCP", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"));

            HttpResponseMessage response = await m_client.SendAsync(new HttpRequestMessage(new HttpMethod(method), FlowsUrl));

            Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            Assert.Equal(new[] { "GET" }, response.Content.Headers.Allow);
        }

        // ServiceHost snapshot

        [Fact]
        public void GetExternalFlowsSnapshot_WhenConfigurationIsNotLoaded_ThrowsInvalidOperationException()
        {
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => m_host.GetExternalFlowsSnapshot(out string[] _));

            Assert.Equal("The service configuration has not been loaded yet.", exception.Message);
        }

        [Fact]
        public void GetExternalFlowsSnapshot_WithMalformedFlow_ReturnsEveryFlowAndOneWarningPerBrokenFlow()
        {
            SeedConfiguration(
                Flow("Flow-OK", "transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1"),
                "name=Flow-Broken;enabled=false");

            ExternalFlowDto[] flows = m_host.GetExternalFlowsSnapshot(out string[] warnings);

            Assert.Equal(2, flows.Length);
            string warning = Assert.Single(warnings);
            Assert.Contains("Flow-Broken", warning);
        }

        public void Dispose()
        {
            m_client.Dispose();
            SetCurrentServiceHost(null);
        }

        #endregion
    }
}

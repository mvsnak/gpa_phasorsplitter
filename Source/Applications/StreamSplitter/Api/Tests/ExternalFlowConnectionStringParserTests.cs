//******************************************************************************************************
//  ExternalFlowConnectionStringParserTests.cs - Gbtc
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
using System.Collections.Generic;
using StreamSplitter.Api.Models;
using Xunit;

namespace StreamSplitter.Api.Tests
{
    public class ExternalFlowConnectionStringParserTests
    {
        #region [ Methods ]

        private static ProxyConnection CreateConnection(string sourceSettings)
        {
            return new ProxyConnection
            {
                ConnectionString = $"name=Flow-A;enabled=false;sourceSettings={{{sourceSettings}}};proxySettings={{protocol=Tcp;port=4713}}"
            };
        }

        // TCP (scenarios 2 and 5)

        [Fact]
        public void Parse_WhenTcpWithTwoServers_ReturnsAllPairsAndFirstPort()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712,10.0.0.2:4713;accessID=1234");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(1234, flow.Idcode);
            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Equal(new[] { "10.0.0.1:4712", "10.0.0.2:4713" }, flow.Servers);
            Assert.Equal(4712, flow.Port);
            Assert.Null(flow.LocalPort);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenServerEntriesCarryAccessIdSuffixAndNoAccessId_StripsSuffixAndUsesItAsIdcode()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712/77,10.0.0.2:4712/77");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(77, flow.Idcode);
            Assert.Equal(new[] { "10.0.0.1:4712", "10.0.0.2:4712" }, flow.Servers);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenAccessIdAndServerSuffixBothPresent_AccessIdWins()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712/200;accessID=100");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(100, flow.Idcode);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenKeysUseDifferentCase_StillInterpretsThem()
        {
            ProxyConnection connection = CreateConnection("TRANSPORTPROTOCOL=tcp;Server=10.0.0.1:4712;ACCESSID=9");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(9, flow.Idcode);
            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Equal(new[] { "10.0.0.1:4712" }, flow.Servers);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenTcpListenerWithoutServer_UsesPortAndOmitsServers()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;port=4712;accessID=3");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Equal(4712, flow.Port);
            Assert.Null(flow.Servers);
            Assert.Null(flow.LocalPort);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenTcpHasNeitherServerNorPort_ReportsWarningAndKeepsOtherFields()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;accessID=3");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(3, flow.Idcode);
            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Null(flow.Port);
            Assert.Null(flow.Servers);
            Assert.Contains("server and port are missing", warning);
        }

        [Fact]
        public void Parse_WhenSomeServerEntriesAreInvalid_KeepsTheValidOnesAndReportsWarning()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712,not-a-pair;accessID=1");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(new[] { "10.0.0.1:4712" }, flow.Servers);
            Assert.Equal(4712, flow.Port);
            Assert.Contains("not a valid IP:port pair", warning);
        }

        [Theory]
        [InlineData("10.0.0.1")]
        [InlineData("10.0.0.1:abc")]
        [InlineData("10.0.0.1:0")]
        [InlineData("10.0.0.1:70000")]
        [InlineData(":4712")]
        public void Parse_WhenNoServerEntryIsValid_ReturnsNullServersAndPortWithWarning(string server)
        {
            ProxyConnection connection = CreateConnection($"transportProtocol=Tcp;server={server};accessID=1");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Null(flow.Servers);
            Assert.Null(flow.Port);
            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Contains("server has no valid IP:port pair", warning);
        }

        // UDP (scenarios 3a and 3b)

        [Fact]
        public void Parse_WhenUdpSpontaneous_ReturnsLocalPortAndOmitsServers()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Udp;localport=4713;accessID=5678");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Disconnected, out string warning);

            Assert.Equal(5678, flow.Idcode);
            Assert.Equal("UDP", flow.ConnectionType);
            Assert.Equal(4713, flow.LocalPort);
            Assert.Equal(4713, flow.Port);
            Assert.Null(flow.Servers);
            Assert.Null(warning);
        }

        [Fact]
        public void Parse_WhenUdpCommanded_OmitsServersEvenThoughTheStringHasOne()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Udp;server=10.0.0.9;localport=5678;remoteport=4712;accessID=5678");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal("UDP", flow.ConnectionType);
            Assert.Equal(5678, flow.LocalPort);
            Assert.Equal(5678, flow.Port);
            Assert.Null(flow.Servers);
            Assert.Null(warning);
        }

        [Theory]
        [InlineData("")]
        [InlineData(";localport=abc")]
        [InlineData(";localport=0")]
        [InlineData(";localport=70000")]
        public void Parse_WhenUdpLocalPortIsMissingOrInvalid_ReturnsNullPortsWithWarning(string localPortSetting)
        {
            ProxyConnection connection = CreateConnection($"transportProtocol=Udp;accessID=1{localPortSetting}");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal("UDP", flow.ConnectionType);
            Assert.Null(flow.LocalPort);
            Assert.Null(flow.Port);
            Assert.Contains("localport is missing or not a valid port", warning);
        }

        // IDCODE (scenario 5 and 9)

        [Fact]
        public void Parse_WhenThereIsNoAccessIdAnywhere_ReturnsNullIdcodeAndWarningWithFlowName()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Null(flow.Idcode);
            Assert.Equal("TCP", flow.ConnectionType);
            Assert.Equal(new[] { "10.0.0.1:4712" }, flow.Servers);
            Assert.Contains("Flow-A", warning);
            Assert.Contains("accessID is missing", warning);
        }

        [Theory]
        [InlineData("abc")]
        [InlineData("-1")]
        [InlineData("65536")]
        [InlineData("")]
        public void Parse_WhenAccessIdIsNotAValidIdcode_ReturnsNullIdcodeWithWarning(string accessId)
        {
            ProxyConnection connection = CreateConnection($"transportProtocol=Tcp;server=10.0.0.1:4712;accessID={accessId}");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Null(flow.Idcode);
            Assert.Contains("accessID is not a valid IDCODE", warning);
        }

        // Malformed configuration (scenario 9)

        [Fact]
        public void Parse_WhenConnectionHasNoSourceSettings_ReturnsNullFieldsWithWarningAndDoesNotThrow()
        {
            ProxyConnection connection = new ProxyConnection { ConnectionString = "name=Empty;enabled=false" };

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Disabled, out string warning);

            Assert.Null(flow.Idcode);
            Assert.Null(flow.ConnectionType);
            Assert.Null(flow.Port);
            Assert.Null(flow.Servers);
            Assert.Null(flow.LocalPort);
            Assert.Equal(ConnectionState.Disabled, flow.Status);
            Assert.Contains("sourceSettings is missing or empty", warning);
        }

        [Fact]
        public void Parse_WhenTransportProtocolIsMissing_ReturnsNullConnectionTypeWithWarning()
        {
            ProxyConnection connection = CreateConnection("server=10.0.0.1:4712;accessID=1");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Equal(1, flow.Idcode);
            Assert.Null(flow.ConnectionType);
            Assert.Null(flow.Port);
            Assert.Null(flow.Servers);
            Assert.Contains("transportProtocol is missing", warning);
        }

        [Theory]
        [InlineData("Serial")]
        [InlineData("File")]
        [InlineData("xyz")]
        public void Parse_WhenTransportProtocolIsNeitherTcpNorUdp_ReturnsNullConnectionTypeWithWarning(string protocol)
        {
            ProxyConnection connection = CreateConnection($"transportProtocol={protocol};accessID=1");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.Null(flow.ConnectionType);
            Assert.Contains("transportProtocol is not TCP or UDP", warning);
        }

        [Fact]
        public void Parse_WhenWarningIsProduced_DoesNotLeakTheConnectionStringContent()
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=SECRET-HOST:xyz");

            ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Connected, out string warning);

            Assert.NotNull(warning);
            Assert.DoesNotContain("SECRET-HOST", warning);
            Assert.DoesNotContain("sourceSettings=", warning);
        }

        [Fact]
        public void Parse_WhenFlowNameHasLineBreaks_WarningStaysOnASingleLine()
        {
            ProxyConnection connection = new ProxyConnection { ConnectionString = "name=Flow\r\nFAKE LOG LINE;enabled=false" };

            ExternalFlowConnectionStringParser.Parse(connection, ConnectionState.Disabled, out string warning);

            Assert.NotNull(warning);
            Assert.DoesNotContain("\r", warning);
            Assert.DoesNotContain("\n", warning);
            Assert.Contains("Flow  FAKE LOG LINE", warning);
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("", "")]
        [InlineData("Flow-A", "Flow-A")]
        [InlineData("a\r\nb\tc", "a  b c")]
        public void SanitizeForLog_ReplacesControlCharactersWithSpaces(string value, string expected)
        {
            Assert.Equal(expected, ExternalFlowConnectionStringParser.SanitizeForLog(value));
        }

        // Status (scenario 4)

        public static IEnumerable<object[]> AllConnectionStates()
        {
            foreach (ConnectionState state in Enum.GetValues(typeof(ConnectionState)))
                yield return new object[] { state };
        }

        [Theory]
        [MemberData(nameof(AllConnectionStates))]
        public void Parse_ForAnyConnectionState_CopiesTheStatusWithoutRecalculation(ConnectionState state)
        {
            ProxyConnection connection = CreateConnection("transportProtocol=Tcp;server=10.0.0.1:4712;accessID=1");

            ExternalFlowDto flow = ExternalFlowConnectionStringParser.Parse(connection, state, out string _);

            Assert.Equal(state, flow.Status);
        }

        [Fact]
        public void Parse_WhenConnectionIsNull_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
                ExternalFlowConnectionStringParser.Parse(null, ConnectionState.Connected, out string _));

            Assert.Equal("connection", exception.ParamName);
        }

        #endregion
    }
}

//******************************************************************************************************
//  ExternalFlowDto.cs - Gbtc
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

using Newtonsoft.Json;

namespace StreamSplitter.Api.Models
{
    /// <summary>
    /// Read-only data transfer object describing one PMU flow (proxy connection) for external
    /// monitoring tools such as Zabbix and Grafana.
    /// </summary>
    /// <remarks>
    /// Only the fields listed here are exposed. The JSON property names are part of a stable contract
    /// consumed by JSONPath pre-processing, so they are fixed with <see cref="JsonPropertyAttribute"/>.
    /// <c>idcode</c>, <c>status</c>, <c>tipoConexao</c> and <c>porta</c> are always present (with a
    /// <c>null</c> value when they cannot be interpreted), while <c>server</c> and <c>localPort</c> are
    /// omitted from the payload when they do not apply to the flow protocol.
    /// </remarks>
    public sealed class ExternalFlowDto
    {
        #region [ Constructors ]

        /// <summary>
        /// Creates a new <see cref="ExternalFlowDto"/>.
        /// </summary>
        /// <param name="idcode">IDCODE (<c>accessID</c>) of the flow, or <c>null</c> when unknown.</param>
        /// <param name="status">Runtime <see cref="ConnectionState"/> reported by the Stream Splitter.</param>
        /// <param name="connectionType">Connection type, <c>"TCP"</c> or <c>"UDP"</c>, or <c>null</c> when unknown.</param>
        /// <param name="port">Main port of the flow, or <c>null</c> when unknown.</param>
        /// <param name="servers">TCP <c>IP:port</c> pairs, or <c>null</c> when not applicable.</param>
        /// <param name="localPort">UDP local port, or <c>null</c> when not applicable.</param>
        internal ExternalFlowDto(int? idcode, ConnectionState status, string connectionType, int? port, string[] servers, int? localPort)
        {
            Idcode = idcode;
            Status = status;
            ConnectionType = connectionType;
            Port = port;
            Servers = servers;
            LocalPort = localPort;
        }

        #endregion

        #region [ Properties ]

        /// <summary>
        /// Gets the IDCODE of the flow, taken from the <c>accessID</c> of its connection string.
        /// <c>null</c> when it cannot be determined.
        /// </summary>
        [JsonProperty("idcode")]
        public int? Idcode { get; }

        /// <summary>
        /// Gets the connection status exactly as reported by the Stream Splitter (for example
        /// <c>Connected</c>, <c>Disconnected</c> or <c>Disabled</c>), without any additional treatment.
        /// </summary>
        [JsonProperty("status")]
        public ConnectionState Status { get; }

        /// <summary>
        /// Gets the connection type of the flow: <c>TCP</c> or <c>UDP</c>. <c>null</c> when it cannot be
        /// determined.
        /// </summary>
        [JsonProperty("tipoConexao")]
        public string ConnectionType { get; }

        /// <summary>
        /// Gets the main port of the flow: the port of the first server for TCP, or the local port for
        /// UDP. <c>null</c> when it cannot be determined.
        /// </summary>
        [JsonProperty("porta")]
        public int? Port { get; }

        /// <summary>
        /// Gets the list of configured <c>IP:port</c> pairs. Present only for TCP flows.
        /// </summary>
        [JsonProperty("server", NullValueHandling = NullValueHandling.Ignore)]
        public string[] Servers { get; }

        /// <summary>
        /// Gets the local port used to receive data. Present only for UDP flows.
        /// </summary>
        [JsonProperty("localPort", NullValueHandling = NullValueHandling.Ignore)]
        public int? LocalPort { get; }

        #endregion
    }
}

//******************************************************************************************************
//  ExternalFlowConnectionStringParser.cs - Gbtc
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

using GSF;
using StreamSplitter.Api.Models;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StreamSplitter.Api
{
    /// <summary>
    /// Extracts the fields exposed by the external flows monitoring endpoint from the settings of a
    /// <see cref="ProxyConnection"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The extraction follows the reference parser of the Gestor de Base
    /// (<c>StreamSplitterConnectionStringParser</c>): keys are case-insensitive and <c>server</c>
    /// entries may carry an <c>/accessID</c> suffix. The values are read exactly as stored in the
    /// connection string; no composition rule is re-applied here.
    /// </para>
    /// <para>
    /// This parser never throws for missing or malformed data. Fields that cannot be interpreted come
    /// back as <c>null</c> and the occurrence is described in the <c>warning</c> output so the caller
    /// can log it, which keeps one broken flow from affecting the others.
    /// </para>
    /// </remarks>
    internal static class ExternalFlowConnectionStringParser
    {
        #region [ Static ]

        // Static Fields
        private const string TcpConnectionType = "TCP";
        private const string UdpConnectionType = "UDP";
        private const int MaxPort = 65535;
        private const int MaxAccessId = 65535;

        // Static Methods

        /// <summary>
        /// Builds the <see cref="ExternalFlowDto"/> of a <see cref="ProxyConnection"/>.
        /// </summary>
        /// <param name="connection">Connection whose <see cref="ProxyConnection.SourceSettings"/> is interpreted.</param>
        /// <param name="status">Runtime state reported by the Stream Splitter; copied to the result untouched.</param>
        /// <param name="warning">
        /// Description of the fields that could not be interpreted, or <c>null</c> when everything was
        /// read. Never contains the connection string itself.
        /// </param>
        /// <returns>The flow data, with <c>null</c> in every field that could not be interpreted.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="connection"/> is <c>null</c>.</exception>
        public static ExternalFlowDto Parse(ProxyConnection connection, ConnectionState status, out string warning)
        {
            if (connection is null)
                throw new ArgumentNullException(nameof(connection));

            List<string> issues = new List<string>();
            Dictionary<string, string> settings = ParseSettings(connection.SourceSettings, issues);

            string connectionType = ParseConnectionType(settings, issues);
            int? idcode = null;
            int? port = null;
            int? localPort = null;
            string[] servers = null;
            int? serverSuffixAccessId = null;

            if (connectionType == TcpConnectionType)
            {
                if (settings.ContainsKey("server"))
                {
                    servers = ParseServers(settings["server"], issues, out port, out serverSuffixAccessId);
                }
                else if (settings.TryGetValue("port", out string listenerPort) && TryParsePort(listenerPort, out int parsedListenerPort))
                {
                    // A TCP source without "server" listens on "port" instead of connecting out
                    port = parsedListenerPort;
                }
                else
                {
                    issues.Add("server and port are missing");
                }
            }
            else if (connectionType == UdpConnectionType)
            {
                localPort = ParseLocalPort(settings, issues);
                port = localPort;
            }

            if (settings.TryGetValue("accessID", out string accessIdText))
            {
                if (TryParseAccessId(accessIdText, out int accessId))
                    idcode = accessId;
                else
                    issues.Add("accessID is not a valid IDCODE");
            }
            else if (serverSuffixAccessId.HasValue)
            {
                idcode = serverSuffixAccessId;
            }
            else
            {
                issues.Add("accessID is missing");
            }

            warning = issues.Count == 0 ? null : $"Flow '{SanitizeForLog(connection.Name)}' has fields that could not be interpreted: {string.Join("; ", issues)}.";

            return new ExternalFlowDto(idcode, status, connectionType, port, servers, localPort);
        }

        /// <summary>
        /// Replaces control characters (line breaks included) with a space so a flow name cannot forge
        /// additional log lines.
        /// </summary>
        /// <param name="value">Text to be written to the log.</param>
        /// <returns>The text with every control character replaced by a space.</returns>
        public static string SanitizeForLog(string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            char[] characters = value.ToCharArray();

            for (int i = 0; i < characters.Length; i++)
            {
                if (char.IsControl(characters[i]))
                    characters[i] = ' ';
            }

            return new string(characters);
        }

        private static Dictionary<string, string> ParseSettings(string sourceSettings, List<string> issues)
        {
            Dictionary<string, string> settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (string.IsNullOrWhiteSpace(sourceSettings))
            {
                issues.Add("sourceSettings is missing or empty");
                return settings;
            }

            try
            {
                foreach (KeyValuePair<string, string> pair in sourceSettings.ParseKeyValuePairs())
                    settings[pair.Key.Trim()] = pair.Value?.Trim();
            }
            catch (Exception)
            {
                // The parsing contract is "never throw": an unreadable source is reported as a warning
                // and every field of this flow stays null, so the other flows are not affected.
                settings.Clear();
                issues.Add("sourceSettings could not be parsed");
            }

            return settings;
        }

        private static string ParseConnectionType(Dictionary<string, string> settings, List<string> issues)
        {
            if (!settings.TryGetValue("transportProtocol", out string protocol) || string.IsNullOrWhiteSpace(protocol))
            {
                if (settings.Count > 0)
                    issues.Add("transportProtocol is missing");

                return null;
            }

            if (protocol.Equals("Tcp", StringComparison.OrdinalIgnoreCase))
                return TcpConnectionType;

            if (protocol.Equals("Udp", StringComparison.OrdinalIgnoreCase))
                return UdpConnectionType;

            issues.Add("transportProtocol is not TCP or UDP");
            return null;
        }

        private static string[] ParseServers(string serverList, List<string> issues, out int? firstPort, out int? firstSuffixAccessId)
        {
            firstPort = null;
            firstSuffixAccessId = null;

            if (string.IsNullOrWhiteSpace(serverList))
            {
                issues.Add("server is empty");
                return null;
            }

            List<string> servers = new List<string>();

            foreach (string rawEntry in serverList.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string entry = rawEntry.Trim();
                int suffixIndex = entry.IndexOf('/');
                string hostPort = suffixIndex >= 0 ? entry.Substring(0, suffixIndex) : entry;
                int colonIndex = hostPort.LastIndexOf(':');

                if (colonIndex <= 0 || !TryParsePort(hostPort.Substring(colonIndex + 1), out int entryPort))
                {
                    issues.Add("server has an entry that is not a valid IP:port pair");
                    continue;
                }

                servers.Add($"{hostPort.Substring(0, colonIndex).Trim()}:{entryPort.ToString(CultureInfo.InvariantCulture)}");

                if (!firstPort.HasValue)
                    firstPort = entryPort;

                if (!firstSuffixAccessId.HasValue && suffixIndex >= 0 && TryParseAccessId(entry.Substring(suffixIndex + 1), out int suffixAccessId))
                    firstSuffixAccessId = suffixAccessId;
            }

            if (servers.Count == 0)
            {
                issues.Add("server has no valid IP:port pair");
                return null;
            }

            return servers.ToArray();
        }

        private static int? ParseLocalPort(Dictionary<string, string> settings, List<string> issues)
        {
            if (settings.TryGetValue("localport", out string localPortText) && TryParsePort(localPortText, out int localPort))
                return localPort;

            issues.Add("localport is missing or not a valid port");
            return null;
        }

        private static bool TryParsePort(string text, out int port)
        {
            return int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port >= 1 && port <= MaxPort;
        }

        private static bool TryParseAccessId(string text, out int accessId)
        {
            return int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out accessId) && accessId <= MaxAccessId;
        }

        #endregion
    }
}

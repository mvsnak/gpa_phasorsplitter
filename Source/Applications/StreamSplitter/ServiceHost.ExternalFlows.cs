//******************************************************************************************************
//  ServiceHost.ExternalFlows.cs - Gbtc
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
//       Kept in its own partial file so the ONS-specific snapshot stays isolated from ServiceHost.cs
//       and easy to merge with the GPA upstream.
//
//******************************************************************************************************

using StreamSplitter.Api;
using StreamSplitter.Api.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StreamSplitter
{
    public sealed partial class ServiceHost
    {
        #region [ Methods ]

        /// <summary>
        /// Returns a thread-safe snapshot of every configured flow as <see cref="ExternalFlowDto"/>
        /// instances for the external monitoring endpoint, obtained under the same lock used to guard
        /// configuration mutations. The status of each flow is the runtime state reported by the
        /// Stream Splitter, without any recalculation.
        /// </summary>
        /// <param name="warnings">
        /// Descriptions of the flows whose settings could not be fully interpreted, so the caller can
        /// log them. Empty when every flow was read completely.
        /// </param>
        /// <returns>One <see cref="ExternalFlowDto"/> per configured connection; empty when none exists.</returns>
        /// <exception cref="InvalidOperationException">The service configuration has not been loaded yet.</exception>
        internal ExternalFlowDto[] GetExternalFlowsSnapshot(out string[] warnings)
        {
            List<string> collectedWarnings = new List<string>();
            List<ExternalFlowDto> flows = new List<ExternalFlowDto>();

            lock (m_streamSplitters)
            {
                if (m_currentConfiguration is null)
                    throw new InvalidOperationException("The service configuration has not been loaded yet.");

                foreach (ProxyConnection connection in m_currentConfiguration.ToArray())
                {
                    ConnectionState status = GetRuntimeConnectionState(connection.ID);

                    try
                    {
                        flows.Add(ExternalFlowConnectionStringParser.Parse(connection, status, out string warning));

                        if (warning != null)
                            collectedWarnings.Add(warning);
                    }
                    catch (Exception ex)
                    {
                        // One unexpected failure must not hide the remaining flows: report this one
                        // with null fields and keep going.
                        flows.Add(new ExternalFlowDto(null, status, null, null, null, null));
                        collectedWarnings.Add($"Flow '{ExternalFlowConnectionStringParser.SanitizeForLog(connection.Name)}' could not be read ({ex.GetType().Name}).");
                    }
                }
            }

            warnings = collectedWarnings.ToArray();
            return flows.ToArray();
        }

        #endregion
    }
}

//******************************************************************************************************
//  ExternalFlowsResponseDto.cs - Gbtc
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
using Newtonsoft.Json;

namespace StreamSplitter.Api.Models
{
    /// <summary>
    /// Response envelope of the external flows monitoring endpoint: a snapshot, taken at request time,
    /// of every PMU flow configured in the queried Stream Splitter.
    /// </summary>
    public sealed class ExternalFlowsResponseDto
    {
        #region [ Constructors ]

        /// <summary>
        /// Creates a new <see cref="ExternalFlowsResponseDto"/>.
        /// </summary>
        /// <param name="generatedAt">UTC moment at which the snapshot was taken.</param>
        /// <param name="flows">Flows configured in the Stream Splitter; an empty array when there are none.</param>
        /// <exception cref="ArgumentNullException"><paramref name="flows"/> is <c>null</c>.</exception>
        internal ExternalFlowsResponseDto(DateTime generatedAt, ExternalFlowDto[] flows)
        {
            GeneratedAt = generatedAt;
            Flows = flows ?? throw new ArgumentNullException(nameof(flows));
        }

        #endregion

        #region [ Properties ]

        /// <summary>
        /// Gets the UTC moment at which this snapshot was generated.
        /// </summary>
        [JsonProperty("geradoEm")]
        public DateTime GeneratedAt { get; }

        /// <summary>
        /// Gets the flows configured in the queried Stream Splitter. Empty when none is configured.
        /// </summary>
        [JsonProperty("fluxos")]
        public ExternalFlowDto[] Flows { get; }

        #endregion
    }
}

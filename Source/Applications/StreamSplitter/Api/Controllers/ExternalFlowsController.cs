//******************************************************************************************************
//  ExternalFlowsController.cs - Gbtc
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

using GSF.Diagnostics;
using StreamSplitter.Api.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Web.Http;
using System.Web.Http.Description;

namespace StreamSplitter.Api.Controllers
{
    /// <summary>
    /// Read-only endpoint that exposes the status and connection parameters of the PMU flows
    /// configured in this Stream Splitter, for external monitoring tools such as Zabbix and Grafana.
    /// </summary>
    /// <remarks>
    /// Each Stream Splitter instance (RIO or BSB) returns only its own flows. The endpoint accepts
    /// only <c>GET</c>; any other method is answered with 405 by the attribute routing.
    /// </remarks>
    [RoutePrefix("api/externo/fluxos")]
    public class ExternalFlowsController : ApiController
    {
        #region [ Members ]

        // Constants
        private const string ConfigurationNotLoadedDetail = "The service configuration has not been loaded yet.";

        // Fields
        private static readonly LogPublisher s_log =
            Logger.CreatePublisher(typeof(ExternalFlowsController), MessageClass.Application);

        #endregion [ Members ]

        #region [ Methods ]

        /// <summary>
        /// Returns a snapshot, taken at the moment of the request and never cached, of every PMU flow
        /// configured in this Stream Splitter.
        /// </summary>
        /// <returns>
        /// 200 OK with an <see cref="ExternalFlowsResponseDto"/>; 503 when the service configuration
        /// is not loaded yet.
        /// </returns>
        /// <remarks>
        /// <para>
        /// Every flow carries <c>idcode</c> (the <c>accessID</c> of the flow), <c>status</c> (the state
        /// reported by the Stream Splitter, without recalculation), <c>tipoConexao</c> (<c>TCP</c> or
        /// <c>UDP</c>) and <c>porta</c>. TCP flows also carry <c>server</c> (all configured
        /// <c>IP:port</c> pairs) and UDP flows also carry <c>localPort</c>; fields that do not apply to
        /// the protocol are omitted. A flow whose settings cannot be interpreted is still returned,
        /// with <c>null</c> in the fields that could not be read.
        /// </para>
        /// Example:
        /// <code>
        ///{
        ///"geradoEm": "2026-12-16T12:00:00Z",
        ///"fluxos": [
        ///{ "idcode": 1234, "status": "Connected", "tipoConexao": "TCP", "porta": 4712, "server": ["10.0.0.1:4712", "10.0.0.2:4712"] },
        ///{ "idcode": 5678, "status": "Disconnected", "tipoConexao": "UDP", "porta": 4713, "localPort": 4713 }
        ///]
        ///}
        /// </code>
        /// </remarks>
        /// <response code="200">
        /// Snapshot of the configured flows. <c>fluxos</c> is an empty array when no connection is configured.
        /// </response>
        /// <response code="503">The service configuration has not been loaded yet.</response>
        [HttpGet, Route("")]
        [ResponseType(typeof(ExternalFlowsResponseDto))]
        public IHttpActionResult GetFlows()
        {
            string correlationId = GetCorrelationId();

            s_log.Publish(
                MessageLevel.Info,
                "GetFlows",
                $"GET /api/externo/fluxos requested. CorrelationId={correlationId}");

            ServiceHost host = ServiceHost.Current;

            if (host is null)
                return ConfigurationNotLoaded(correlationId);

            ExternalFlowDto[] flows;
            string[] warnings;

            try
            {
                flows = host.GetExternalFlowsSnapshot(out warnings);
            }
            catch (InvalidOperationException)
            {
                return ConfigurationNotLoaded(correlationId);
            }

            foreach (string warning in warnings)
            {
                s_log.Publish(
                    MessageLevel.Warning,
                    "GetFlows",
                    $"{warning} CorrelationId={correlationId}");
            }

            s_log.Publish(
                MessageLevel.Info,
                "GetFlows",
                $"Returning {flows.Length} flow(s). CorrelationId={correlationId}");

            // Truncated to the second to keep the timestamp format stable for JSONPath consumers
            DateTime now = DateTime.UtcNow;
            DateTime generatedAt = new DateTime(now.Ticks - now.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);

            HttpResponseMessage response = Request.CreateResponse(HttpStatusCode.OK, new ExternalFlowsResponseDto(generatedAt, flows));

            // Each call is a fresh snapshot: forbid any intermediate cache from serving an old one
            response.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true, NoCache = true };

            return ResponseMessage(response);
        }

        private IHttpActionResult ConfigurationNotLoaded(string correlationId)
        {
            s_log.Publish(
                MessageLevel.Warning,
                "GetFlows",
                $"Configuration not yet loaded. Returning 503. CorrelationId={correlationId}");

            return Content(HttpStatusCode.ServiceUnavailable, new
            {
                status = 503,
                title = "Service Unavailable",
                detail = ConfigurationNotLoadedDetail
            });
        }

        private string GetCorrelationId()
        {
            // The value comes from the caller and is written to the log: strip control characters
            if (Request.Headers.TryGetValues("X-Correlation-Id", out IEnumerable<string> values))
                return ExternalFlowConnectionStringParser.SanitizeForLog(values.FirstOrDefault()) ?? Guid.NewGuid().ToString();

            return Guid.NewGuid().ToString();
        }

        #endregion [ Methods ]
    }
}

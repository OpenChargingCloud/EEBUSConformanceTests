/*
 * Copyright (c) 2014-2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of EEBUSConformanceTests <https://github.com/OpenChargingCloud/EEBUSConformanceTests>
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Net;
using System.Net.Sockets;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// A TCP relay in front of our own SHIP server, which accepts a connection
    /// and then does nothing until it is told to go on.
    ///
    /// Two devices connecting to each other at the same moment is a matter of
    /// milliseconds, and a test which hopes for it proves nothing on the day it
    /// does not happen. Here the peer is caught in the middle of connecting, for
    /// as long as it takes us to connect to it.
    /// </summary>
    public sealed class HoldingTCPRelay : IAsyncDisposable
    {

        #region Data

        private readonly TcpListener              listener;
        private readonly UInt16                   targetPort;
        private readonly TaskCompletionSource     held       = new (TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource     released   = new (TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationTokenSource  stopped    = new ();
        private readonly Task                     accepting;

        #endregion

        #region Properties

        /// <summary>
        /// The TCP port the relay listens on, at every address of this machine.
        /// </summary>
        public UInt16  TCPPort    { get; }

        /// <summary>
        /// Somebody has connected and is waiting.
        /// </summary>
        public Task    Held
            => held.Task;

        #endregion

        #region Constructor(s)

        /// <summary>
        /// Start a relay.
        /// </summary>
        /// <param name="TargetPort">The TCP port on this machine to relay to.</param>
        public HoldingTCPRelay(UInt16 TargetPort)
        {

            this.targetPort  = TargetPort;
            this.listener    = TcpListener.Create(0);

            this.listener.Start();

            this.TCPPort     = (UInt16) ((IPEndPoint) listener.LocalEndpoint).Port;
            this.accepting   = Accept();

        }

        #endregion


        #region Release()

        /// <summary>
        /// Let everybody through, from now on.
        /// </summary>
        public void Release()
            => released.TrySetResult();

        #endregion

        #region (private) Accept() / Relay(Incoming)

        private async Task Accept()
        {

            var relays = new List<Task>();

            try
            {
                while (true)
                {

                    var incoming = await listener.AcceptTcpClientAsync(stopped.Token);

                    held.TrySetResult();
                    relays.Add(Relay(incoming));

                }
            }
            catch (Exception) when (stopped.IsCancellationRequested)
            { }

            await Task.WhenAll(relays);

        }

        private async Task Relay(TcpClient Incoming)
        {

            using var incoming = Incoming;
            using var outgoing = new TcpClient();

            try
            {

                await released.Task.WaitAsync(stopped.Token);
                await outgoing.ConnectAsync(IPAddress.Loopback, targetPort, stopped.Token);

                // As soon as one side has hung up, so does the relay.
                await Task.WhenAny(
                          incoming.GetStream().CopyToAsync(outgoing.GetStream(), stopped.Token),
                          outgoing.GetStream().CopyToAsync(incoming.GetStream(), stopped.Token)
                      );

            }
            catch (Exception e) when (e is IOException or SocketException or OperationCanceledException)
            { }

        }

        #endregion

        #region DisposeAsync()

        public async ValueTask DisposeAsync()
        {

            await stopped.CancelAsync();

            listener.Stop();

            await accepting;

            stopped.Dispose();

        }

        #endregion

    }

}

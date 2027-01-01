/*
 * Copyright (c) 2014-2027 GraphDefined GmbH <achim.friedland@graphdefined.com>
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

using System.Security.Cryptography.X509Certificates;

using Microsoft.Extensions.Time.Testing;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.EEBUS.Conformance.tests;
using cloud.charging.open.protocols.EEBUS.SHIP;
using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.SPINE.Model;
using cloud.charging.open.protocols.EEBUS.UseCases;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// Our charging station and the control box of eebus-go, connected.
    ///
    /// There are two of them: the one of enbility, which is what is in the field,
    /// and the one of the fork evcc maintains and means to be its successor. The
    /// examples are nearly the same, the stacks below them are drifting apart.
    ///
    /// The control box is the energy guard of "Limitation of Power Consumption"
    /// and of "Limitation of Power Production". Every layer is real and foreign
    /// to us: the certificate, TLS, the WebSocket, the SHIP handshake, the
    /// discovery, the heartbeat and the limits.
    ///
    /// The control box is not told where we are, and does not find us unless a
    /// test asks for it: we connect to it directly, so that only the tests about
    /// being found depend on mDNS working in whatever container they run in.
    ///
    /// The control box and everything up to SHIP live in real time. Only the
    /// clock of our own SPINE device is ours to move: whether it falls back after
    /// two minutes of silence, and lets go after two hours, is a question about
    /// that clock and no other.
    /// </summary>
    [Category("Interop")]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public abstract class AControlBoxTests(String Implementation)
    {

        #region Data

        /// <summary>
        /// What the control box sends, five seconds after it has found a
        /// controllable system: 100 watts, in either direction. See
        /// examples/controlbox/main.go of eebus-go.
        /// </summary>
        protected const           Decimal   Limit          = 100;
        protected static readonly TimeSpan  LimitDuration  = new (1, 2, 3);

        /// <summary>
        /// How long our charging station keeps to its failsafe limits when nobody
        /// controls it.
        /// </summary>
        protected static readonly TimeSpan  FailsafeDurationMinimum  = TimeSpan.FromHours(2);

        /// <summary>
        /// How long the control box or our own stack may take for an answer. The
        /// response timeout of the stack is no help here: it is measured with the
        /// clock which only moves when a test moves it.
        /// </summary>
        protected static readonly TimeSpan  Patience         = TimeSpan.FromSeconds(30);

        protected const           String    ConnectionEnded  = "the connection ended";

        /// <summary>
        /// The two control boxes, by their submodule below "libs".
        /// </summary>
        protected const           String    Enbility         = "eebus-go";
        protected const           String    EVCC             = "evcc-eebus-go";

        protected FakeTimeProvider          time         = null!;
        protected SPINELocalDevice          device       = null!;
        protected GoPeer?                   controlBox;

        private   X509Certificate2          certificate  = null!;
        protected SHIPNode                  node         = null!;
        protected SHIPWebSocketEndpoint     endpoint     = null!;
        protected SPINEOverSHIP             spine        = null!;
        private   SHIPMDNSDiscovery?        discovery;
        private   SHIPConnection?           connection;

        private TaskCompletionSource<(SPINERemoteDevice Device, SPINEResponse Response)>  discovered  = null!;

        private TaskCompletionSource        disconnected = null!;

        protected readonly List<String>     problems     = [];

        #endregion

        #region (protected abstract) AddControllableSystems(Entity) / ControllableSystems

        /// <summary>
        /// Make the charging station controllable, before anybody is connected.
        /// </summary>
        /// <param name="Entity">The entity of the charging station.</param>
        protected abstract Task AddControllableSystems(SPINELocalEntity Entity);

        /// <summary>
        /// What was added.
        /// </summary>
        protected abstract IEnumerable<APowerLimitationControllableSystem> ControllableSystems { get; }

        #endregion

        #region (protected virtual) OurSKIIsBigger

        /// <summary>
        /// Whether our SKI has to be the bigger one of the two, or null when it
        /// does not matter. It decides who resolves a double connection.
        /// </summary>
        protected virtual Boolean? OurSKIIsBigger
            => null;

        #endregion

        #region (protected virtual) WhereOthersAre

        /// <summary>
        /// Where our endpoint learns the addresses of others from. By default it
        /// is told where the control box is.
        /// </summary>
        protected virtual ISHIPDiscovery? WhereOthersAre
            => null;

        #endregion

        #region SetUp / TearDown

        [SetUp]
        public async Task SetUp()
        {

            GoToolchain.Require();

            var eebusGo  = TestEnvironment.RequireSubmodule(
                               Implementation switch {
                                   Enbility  => TestEnvironment.EEBUSGo,
                                   EVCC      => TestEnvironment.EVCCEEBUSGo,
                                   _         => throw new ArgumentException($"Unknown implementation '{Implementation}'.")
                               }
                           );

            problems.Clear();

            time         = new FakeTimeProvider(DateTimeOffset.UtcNow);
            var ourSKI   = default(SKI);

            // Both sides make their own certificate, so whose SKI is the bigger one
            // is a matter of luck: start again until it is as the test needs it.
            // With new certificates on both sides, as nearly every SKI is smaller
            // than one which begins with "ff".
            for (var attempt = 0; controlBox is null && attempt < 50; attempt++)
            {

                certificate?.Dispose();
                certificate  = SHIPCertificates.GenerateCertificate("EVSE-Interop");

                Assert.That(SHIPCertificates.TryGetSKI(certificate, out ourSKI, out var error), Is.True, error);

                controlBox   = await GoPeer.Start(
                                         eebusGo,
                                         "./examples/controlbox",
                                         tcpPort => [ "-port",      tcpPort.ToString(),
                                                      "-remoteski", ourSKI. ToString() ]
                                     );

                if (OurSKIIsBigger.HasValue && ourSKI > controlBox.SKI != OurSKIIsBigger.Value)
                {
                    await controlBox.DisposeAsync();
                    controlBox = null;
                }

            }

            Assert.That(controlBox, Is.Not.Null, "No control box with a suitable SKI.");

            node         = new SHIPNode(ourSKI, SHIP_Id.Parse("EVSE-Interop"), new InMemoryTrustStore([ controlBox!.SKI ]));
            endpoint     = new SHIPWebSocketEndpoint(node, certificate, IPPort.Parse(0), Discovery: WhereOthersAre);
            device       = new SPINELocalDevice("d:_i:19667_EVSE-Interop", DeviceTypeType.ChargingStation, TimeProvider: time);
            spine        = new SPINEOverSHIP(node, device);
            discovered   = new (TaskCreationOptions.RunContinuationsAsynchronously);
            disconnected = new (TaskCreationOptions.RunContinuationsAsynchronously);

            node. OnNewConnection += (_, newConnection)           => connection = newConnection;
            spine.OnDiscovered    += (_, remoteDevice, response)  => discovered.TrySetResult((remoteDevice, response));
            spine.OnError         += (_, _, exception)            => Problem($"exception: {exception}");
            spine.OnDisconnected  += (_, _)                       => { Problem(ConnectionEnded); disconnected.TrySetResult(); };

            // Whatever the reference implementation says and we do not accept is
            // a finding, even where the test gets what it wants in the end.
            device.Events.Subscribe<SPINEDatagramRefused>(refused => Problem($"{refused} - {refused.Datagram.Payload?.Cmd?.FirstOrDefault()?.DataFunction}"));

            await AddControllableSystems(device.AddEntity(EntityTypeType.EVSE));

        }

        [TearDown]
        public async Task TearDown()
        {

            foreach (var system in ControllableSystems)
                system.Heartbeat.Dispose();

            if (discovery is not null)
                await discovery.DisposeAsync();

            if (endpoint is not null)
                await endpoint.ShutdownAsync();

            if (spine is not null)
                await spine.DisposeAsync();

            if (controlBox is not null)
                await controlBox.DisposeAsync();

            certificate?.Dispose();

        }

        #endregion

        #region (protected) Problem(Text) / ConnectAndDiscover() / BeFindable() / BeConnectedAndDiscover() / Discover() / WatchTheHeartbeat(EnergyGuard) / LoseTheConnection()

        protected void Problem(String Text)
        {
            lock (problems)
            {
                problems.Add(Text);
            }
        }


        /// <summary>
        /// Connect to the control box and return the entity of its energy guard.
        /// </summary>
        protected async Task<SPINERemoteEntity> ConnectAndDiscover()
        {

            SHIPConnection? ourConnection  = null;

            // It has printed its certificate, but may not be listening yet.
            for (var attempt = 0; ourConnection is null && attempt < 50; attempt++)
            {

                ourConnection = await endpoint.ConnectToAsync("127.0.0.1", IPPort.Parse(controlBox!.TCPPort));

                if (ourConnection is null)
                    await Task.Delay(200);

            }

            Assert.That(ourConnection, Is.Not.Null, "The control box does not accept connections.");

            return await Discover();

        }


        /// <summary>
        /// Listen for connections, and announce ourselves via mDNS, which is how
        /// the control box finds a device it was told to trust. It is not told an
        /// address, neither by its command line nor by us.
        /// </summary>
        /// <param name="TCPPort">The TCP port to announce, if it is not the one we listen on.</param>
        protected async Task BeFindable(UInt16? TCPPort = null)
        {

            if (!TCPPort.HasValue)
                await endpoint.StartAsync();

            // A name of its own for every test: an announcement may outlive the
            // device it was about.
            var name   = $"EVSE-Interop-{node.SKI.ToString()[..8]}";

            discovery  = new SHIPMDNSDiscovery(name);

            await discovery.AnnounceAsync(
                      new SHIPServiceInstance(
                          name,
                          new SHIPServiceTXT(
                              node.SHIPId,
                              node.SKI,
                              endpoint.Path,
                              DeviceBrand:  "GraphDefined",
                              DeviceModel:  "Interop",
                              DeviceType:   "ChargingStation"
                          ),
                          TCPPort ?? endpoint.TCPPort.ToUInt16()
                      )
                  );

        }


        /// <summary>
        /// Wait until the control box has connected to us and return the entity of
        /// its energy guard. We do nothing for it but to be findable.
        /// </summary>
        protected async Task<SPINERemoteEntity> BeConnectedAndDiscover()
        {

            var energyGuard = await Discover();

            Assert.That(connection!.Role, Is.EqualTo(SHIPRoles.Server), "It was us who connected.");

            return energyGuard;

        }


        /// <summary>
        /// Wait until the control box is discovered, whoever has connected to whom.
        /// </summary>
        protected async Task<SPINERemoteEntity> Discover()
        {

            var finished = await Task.WhenAny(discovered.Task, Task.Delay(Patience));

            Assert.That(finished,
                        Is.SameAs(discovered.Task),
                        "The control box was not discovered; " +
                        (connection is null
                             ? "there was no connection at all."
                             : $"SHIP is in state '{connection.State}' ({connection.Error}).") +
                        Environment.NewLine + GoPeer.WithoutKeys(controlBox!.Output));

            var (remoteDevice, response) = await discovered.Task;

            Assert.That(response.IsError, Is.False, response.ToString());

            var energyGuard = remoteDevice.Entities.FirstOrDefault(entity => entity.EntityType == EntityTypeType.GridGuard);

            Assert.That(energyGuard, Is.Not.Null,
                        "The control box has no grid guard: " + String.Join(", ", remoteDevice.Entities));

            return energyGuard!;

        }


        /// <summary>
        /// What a controllable system does first: subscribe to the heartbeat of
        /// the energy guard and read the current one, as the next may be a
        /// minute away.
        /// </summary>
        protected async Task WatchTheHeartbeat(SPINERemoteEntity EnergyGuard)
        {

            var diagnosis     = new UseCaseFeature(FeatureTypeType.DeviceDiagnosis, ControllableSystems.First().Entity, EnergyGuard);
            var subscription  = await diagnosis.Subscribe().WaitAsync(Patience);

            Assert.That(subscription.IsError, Is.False, subscription.ToString());

            var heartbeat     = await diagnosis.RequestData(PowerLimitation.HeartbeatData).WaitAsync(Patience);

            Assert.That(heartbeat.IsError, Is.False, heartbeat.ToString());

            foreach (var system in ControllableSystems)
                Assert.That(system.StateMachine.LastHeartbeat.HasValue, Is.True, "The heartbeat of the control box did not arrive.");

        }


        /// <summary>
        /// The control box loses its power, and everything we know about it is to
        /// be discovered again.
        /// </summary>
        protected async Task LoseTheConnection()
        {

            await controlBox!.Kill();
            await disconnected.Task.WaitAsync(Patience);

            discovered = new (TaskCreationOptions.RunContinuationsAsynchronously);
            connection = null;

        }

        #endregion

    }

}

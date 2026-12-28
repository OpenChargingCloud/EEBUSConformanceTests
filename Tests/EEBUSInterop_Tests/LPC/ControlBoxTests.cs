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

using System.Security.Cryptography.X509Certificates;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.EEBUS.Conformance.tests;
using cloud.charging.open.protocols.EEBUS.SHIP;
using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.SPINE.Model;
using cloud.charging.open.protocols.EEBUS.UseCases;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPC;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// The control box of eebus-go limits our charging station.
    ///
    /// This is the chain § 14a of the German Energy Industry Act is about: the
    /// grid operator's control box is the energy guard of "Limitation of Power
    /// Consumption", and the device behind it has to do what it says. Every
    /// layer is real and foreign to us: the certificate, TLS, the WebSocket, the
    /// SHIP handshake, the discovery, the heartbeat and the limit.
    ///
    /// The control box is not told where we are, and does not find us: we
    /// connect to it directly, so that no test depends on mDNS working in
    /// whatever container it runs in.
    /// </summary>
    [TestFixture]
    [Category("Interop")]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class ControlBoxTests
    {

        #region Data

        /// <summary>
        /// What the control box sends, five seconds after it has found a
        /// controllable system. See examples/controlbox/main.go of eebus-go.
        /// </summary>
        private const           Decimal   Limit          = 100;
        private static readonly TimeSpan  LimitDuration  = new (1, 2, 3);

        private X509Certificate2        certificate  = null!;
        private SHIPNode                node         = null!;
        private SHIPWebSocketEndpoint   endpoint     = null!;
        private SPINELocalDevice        device       = null!;
        private SPINEOverSHIP           spine        = null!;
        private LPCControllableSystem   system       = null!;

        private GoPeer?                 controlBox;

        private TaskCompletionSource<(SPINERemoteDevice Device, SPINEResponse Response)>  discovered  = null!;

        private readonly List<String>   problems     = [];

        #endregion

        #region SetUp / TearDown

        [SetUp]
        public async Task SetUp()
        {

            GoToolchain.Require();
            TestEnvironment.RequireSubmodule(TestEnvironment.EEBUSGo);

            problems.Clear();

            certificate  = SHIPCertificates.GenerateCertificate("EVSE-Interop");

            Assert.That(SHIPCertificates.TryGetSKI(certificate, out var ourSKI, out var error), Is.True, error);

            controlBox   = await GoPeer.Start(
                                     TestEnvironment.EEBUSGo,
                                     "./examples/controlbox",
                                     tcpPort => [ "-port",      tcpPort.ToString(),
                                                  "-remoteski", ourSKI. ToString() ]
                                 );

            node         = new SHIPNode(ourSKI, SHIP_Id.Parse("EVSE-Interop"), new InMemoryTrustStore([ controlBox.SKI ]));
            endpoint     = new SHIPWebSocketEndpoint(node, certificate, IPPort.Parse(0));
            device       = new SPINELocalDevice("d:_i:19667_EVSE-Interop", DeviceTypeType.ChargingStation);
            spine        = new SPINEOverSHIP(node, device);
            discovered   = new (TaskCreationOptions.RunContinuationsAsynchronously);

            spine.OnDiscovered    += (_, remoteDevice, response)  => discovered.TrySetResult((remoteDevice, response));
            spine.OnError         += (_, _, exception)            => Problem($"exception: {exception}");
            spine.OnDisconnected  += (_, _)                       => Problem("the connection ended");

            // Whatever the reference implementation says and we do not accept is
            // a finding, even where the test gets what it wants in the end.
            device.Events.Subscribe<SPINEDatagramRefused>(refused => Problem($"{refused} - {refused.Datagram.Payload?.Cmd?.FirstOrDefault()?.DataFunction}"));

            system       = new LPCControllableSystem(device.AddEntity(EntityTypeType.EVSE)) {
                               FailsafeLimit            = 4200,
                               FailsafeDurationMinimum  = TimeSpan.FromHours(2),
                               ConsumptionNominalMax    = 11000
                           };

            await system.Register();

        }

        [TearDown]
        public async Task TearDown()
        {

            if (system is not null)
                system.Heartbeat.Dispose();

            if (endpoint is not null)
                await endpoint.ShutdownAsync();

            if (spine is not null)
                await spine.DisposeAsync();

            if (controlBox is not null)
                await controlBox.DisposeAsync();

            certificate?.Dispose();

        }

        #endregion

        #region (private) Problem(Text) / ConnectAndDiscover() / WatchTheHeartbeat(EnergyGuard)

        private void Problem(String Text)
        {
            lock (problems)
            {
                problems.Add(Text);
            }
        }


        /// <summary>
        /// Connect to the control box and return the entity of its energy guard.
        /// </summary>
        private async Task<SPINERemoteEntity> ConnectAndDiscover()
        {

            SHIPConnection? connection  = null;

            // It has printed its certificate, but may not be listening yet.
            for (var attempt = 0; connection is null && attempt < 50; attempt++)
            {

                connection = await endpoint.ConnectToAsync("127.0.0.1", IPPort.Parse(controlBox!.TCPPort));

                if (connection is null)
                    await Task.Delay(200);

            }

            Assert.That(connection, Is.Not.Null, "The control box does not accept connections.");

            var finished = await Task.WhenAny(discovered.Task, Task.Delay(TimeSpan.FromSeconds(30)));

            Assert.That(finished,
                        Is.SameAs(discovered.Task),
                        $"The control box was not discovered; SHIP is in state '{connection!.State}' ({connection.Error}).");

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
        private async Task WatchTheHeartbeat(SPINERemoteEntity EnergyGuard)
        {

            var diagnosis     = new UseCaseFeature(FeatureTypeType.DeviceDiagnosis, system.Entity, EnergyGuard);
            var subscription  = await diagnosis.Subscribe();

            Assert.That(subscription.IsError, Is.False, subscription.ToString());

            var heartbeat     = await diagnosis.RequestData(PowerLimitation.HeartbeatData);

            Assert.That(heartbeat.IsError,                          Is.False, heartbeat.ToString());
            Assert.That(system.StateMachine.LastHeartbeat.HasValue, Is.True,  "The heartbeat of the control box did not arrive.");

        }

        #endregion


        #region TheControlBox_IsDiscoveredAsAnEnergyGuard()

        /// <summary>
        /// Both sides find each other's use case, and the control box is one of
        /// the energy guards our controllable system may take orders from.
        /// </summary>
        [Test]
        public async Task TheControlBox_IsDiscoveredAsAnEnergyGuard()
        {

            var energyGuard  = await ConnectAndDiscover();
            var partner      = system.PartnerFor(energyGuard);

            Assert.Multiple(() => {
                Assert.That(energyGuard.Device.DeviceType,    Is.EqualTo(DeviceTypeType.ElectricitySupplySystem));
                Assert.That(partner,                          Is.Not.Null, "The energy guard of the control box was not recognised.");
                Assert.That(partner?.Scenarios,               Is.SupersetOf(new UInt32[] { 1, 2, 3 }));
            });

            await controlBox!.WaitFor("Sending a consumption limit in 5s...");

            Assert.That(problems, Is.Empty);

        }

        #endregion

        #region TheControlBox_LimitsOurChargingStation()

        /// <summary>
        /// The control box sends its limit, we accept it, and it is the limit in
        /// force.
        /// </summary>
        [Test]
        public async Task TheControlBox_LimitsOurChargingStation()
        {

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Sent consumption limit to");
            await controlBox!.WaitFor("Consumption limit accepted.");

            var (value, isActive, duration) = system.ConsumptionLimit;

            Assert.Multiple(() => {
                Assert.That(value,                      Is.EqualTo(Limit));
                Assert.That(isActive,                   Is.True);
                Assert.That(duration,                   Is.EqualTo(LimitDuration).Within(TimeSpan.FromSeconds(30)));
                Assert.That(system.StateMachine.State,  Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(problems,                   Is.Empty);
            });

        }

        #endregion

        #region ALimitWeCannotApply_IsRefusedInAWayTheControlBoxUnderstands()

        /// <summary>
        /// A limit the device cannot apply is refused (section 2.2), and the
        /// control box gets to know it - with a reason, which it prints without
        /// checking whether there is one.
        /// </summary>
        [Test]
        public async Task ALimitWeCannotApply_IsRefusedInAWayTheControlBoxUnderstands()
        {

            system.CanApplyLimit = _ => false;

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Sent consumption limit to");

            var line = await controlBox!.WaitFor("Consumption limit ");

            Assert.Multiple(() => {
                Assert.That(line,                              Does.StartWith("Consumption limit rejected. Code"));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.False);
                Assert.That(system.StateMachine.State,         Is.Not.EqualTo(PowerLimitationState.Limited));
            });

        }

        #endregion

    }

}

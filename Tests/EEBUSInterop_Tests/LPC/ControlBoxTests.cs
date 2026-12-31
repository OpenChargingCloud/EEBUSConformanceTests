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

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.SPINE.Model;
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
    /// Consumption", and the device behind it has to do what it says.
    /// </summary>
    [TestFixture(Enbility)]
    [TestFixture(EVCC)]
    public class ControlBoxTests(String Implementation) : AControlBoxTests(Implementation)
    {

        #region Data

        /// <summary>
        /// What our charging station keeps to when nobody controls it: the 4.2 kW
        /// § 14a leaves every device.
        /// </summary>
        private const    Decimal        FailsafeLimit  = 4200;

        private LPCControllableSystem   system         = null!;

        private readonly List<UInt32>   transitions    = [];

        #endregion

        #region (protected override) AddControllableSystems(Entity) / ControllableSystems

        protected override IEnumerable<APowerLimitationControllableSystem> ControllableSystems
            => system is not null ? [ system ] : [];


        protected override async Task AddControllableSystems(SPINELocalEntity Entity)
        {

            system = new LPCControllableSystem(Entity) {
                         FailsafeLimit            = FailsafeLimit,
                         FailsafeDurationMinimum  = FailsafeDurationMinimum,
                         ConsumptionNominalMax    = 11000
                     };

            system.OnTransition += (_, transition) => {
                                       lock (transitions)
                                       {
                                           transitions.Add(transition.Transition);
                                       }
                                   };

            await system.Register();

        }

        #endregion

        #region (private) BecomeLimited() / LoseTheControlBox()

        /// <summary>
        /// Connect to the control box and wait until its limit is in force.
        /// </summary>
        private async Task BecomeLimited()
        {

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Consumption limit accepted.");

            Assert.That(system.StateMachine.State, Is.EqualTo(PowerLimitationState.Limited));

        }


        /// <summary>
        /// The control box loses its power, and two minutes later our charging
        /// station falls back to its failsafe limit - not earlier, and not
        /// because the connection is gone: what counts is the last heartbeat.
        /// </summary>
        private async Task LoseTheControlBox()
        {

            await LoseTheConnection();

            time.Advance(PowerLimitation.HeartbeatTimeout);

            Assert.That(await system.Check(),       Is.Null,  "120 seconds are still in time.");
            Assert.That(system.StateMachine.State,  Is.EqualTo(PowerLimitationState.Limited));

            time.Advance(TimeSpan.FromSeconds(1));

            Assert.That((await system.Check())?.Transition,  Is.EqualTo(7));

            Assert.Multiple(() => {
                Assert.That(system.StateMachine.State,       Is.EqualTo(PowerLimitationState.FailsafeState));
                Assert.That(system.StateMachine.Limitation,  Is.EqualTo(PowerLimitationApplied.FailsafeLimit));
                Assert.That(system.FailsafeLimit,            Is.EqualTo(FailsafeLimit));
                Assert.That(system.ConsumptionLimit.IsActive, Is.False, "The limit of the control box is no longer the one in force (rule 009).");
            });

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
        /// control box gets to know it - with a reason, which the one of enbility
        /// prints without checking whether there is one.
        /// </summary>
        [Test]
        public async Task ALimitWeCannotApply_IsRefusedInAWayTheControlBoxUnderstands()
        {

            system.CanApplyLimit = _ => false;

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Sent consumption limit to");

            var line = await controlBox!.WaitFor("Consumption limit ");

            Assert.Multiple(() => {
                Assert.That(line,                              Does.StartWith("Consumption limit rejected").
                                                                    And.Contain("cannot apply the limit"));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.False);
                Assert.That(system.StateMachine.State,         Is.Not.EqualTo(PowerLimitationState.Limited));
            });

        }

        #endregion

        #region AsLongAsTheControlBoxBeats_WeStayLimited()

        /// <summary>
        /// The other half of the failsafe state: not to fall into it while the
        /// control box is there. We read its heartbeat once; every later one
        /// comes because we subscribed to it, and it is the only thing between us
        /// and the failsafe limit.
        ///
        /// The control box beats every 58 seconds, and in real time: this test
        /// waits for one of them.
        /// </summary>
        [Test]
        public async Task AsLongAsTheControlBoxBeats_WeStayLimited()
        {

            await BecomeLimited();

            // Together the two steps are more silence than we would tolerate.
            var step       = PowerLimitation.HeartbeatTimeout - TimeSpan.FromSeconds(20);

            time.Advance(step);

            var now        = time.GetUtcNow();
            var stopwatch  = System.Diagnostics.Stopwatch.StartNew();

            while (system.StateMachine.LastHeartbeat != now && stopwatch.Elapsed < TimeSpan.FromSeconds(90))
                await Task.Delay(100);

            Assert.That(system.StateMachine.LastHeartbeat, Is.EqualTo(now), "The control box did not send another heartbeat.");

            time.Advance(step);

            Assert.That(await system.Check(), Is.Null);

            Assert.Multiple(() => {
                Assert.That(system.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(problems,                          Is.Empty);
            });

        }

        #endregion

        #region WhenTheControlBoxDisappears_OurFailsafeLimitApplies_UntilItIsBack()

        /// <summary>
        /// The control box loses its power, we fall back to our failsafe limit,
        /// it comes back as the device it was, and its limit applies again.
        /// </summary>
        [Test]
        public async Task WhenTheControlBoxDisappears_OurFailsafeLimitApplies_UntilItIsBack()
        {

            await BecomeLimited();
            await LoseTheControlBox();

            controlBox!.Restart();

            await BecomeLimited();

            Assert.Multiple(() => {

                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);

                // From "init" to "limited", to the failsafe state, and straight
                // back to "limited": neither the new connection nor a heartbeat
                // alone was a reason to leave the failsafe state.
                Assert.That(transitions,                       Is.EqualTo(new UInt32[] { 2, 7, 9 }));

                Assert.That(problems,                          Is.EqualTo(new[] { ConnectionEnded }));

            });

        }

        #endregion

        #region AfterAPowerFailure_WeConnectAgainByOurselves()

        /// <summary>
        /// The same power failure, but nobody tells us to connect: neither at the
        /// beginning nor when the control box is back. It does not know where we
        /// are, so without us there would be no connection.
        /// </summary>
        [Test]
        public async Task AfterAPowerFailure_WeConnectAgainByOurselves()
        {

            endpoint.Reconnector.KeepConnectedTo(
                controlBox!.SKI,
                "127.0.0.1",
                IPPort.Parse(controlBox.TCPPort)
            );

            await WatchTheHeartbeat(await Discover());
            await controlBox!.WaitFor("Consumption limit accepted.");

            await LoseTheControlBox();

            controlBox!.Restart();

            await WatchTheHeartbeat(await Discover());
            await controlBox!.WaitFor("Consumption limit accepted.");

            Assert.Multiple(() => {
                Assert.That(system.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(transitions,                       Is.EqualTo(new UInt32[] { 2, 7, 9 }));
                Assert.That(problems,                          Is.EqualTo(new[] { ConnectionEnded }));
            });

        }

        #endregion

        #region WhenTheControlBoxStaysAway_WeAreOnOurOwnAfterTheFailsafeDuration()

        /// <summary>
        /// The control box does not come back: the failsafe limit applies for the
        /// failsafe duration minimum, and nothing limits us after it (rule 922).
        /// </summary>
        [Test]
        public async Task WhenTheControlBoxStaysAway_WeAreOnOurOwnAfterTheFailsafeDuration()
        {

            await BecomeLimited();
            await LoseTheControlBox();

            time.Advance(FailsafeDurationMinimum - TimeSpan.FromSeconds(1));

            Assert.That(await system.Check(),                Is.Null,  "The failsafe duration minimum is not over yet.");
            Assert.That(system.StateMachine.Limitation,      Is.EqualTo(PowerLimitationApplied.FailsafeLimit));

            time.Advance(TimeSpan.FromSeconds(1));

            Assert.That((await system.Check())?.Transition,  Is.EqualTo(10));

            Assert.Multiple(() => {
                Assert.That(system.StateMachine.State,       Is.EqualTo(PowerLimitationState.UnlimitedAutonomous));
                Assert.That(system.StateMachine.Limitation,  Is.EqualTo(PowerLimitationApplied.None));
                Assert.That(problems,                        Is.EqualTo(new[] { ConnectionEnded }));
            });

        }

        #endregion

    }

}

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

using NUnit.Framework;

using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPC;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// The other direction: the control box finds our charging station and
    /// connects to it.
    ///
    /// This is what happens in the field. Whoever installs a control box tells it
    /// the SKI of the device it may limit, and nothing else; where that device is
    /// it learns from mDNS. All we do is to announce ourselves and to listen, so
    /// here a foreign implementation reads our announcement, is the TLS and
    /// WebSocket client, and starts the SHIP handshake.
    ///
    /// It needs a network interface which carries multicast, hence the second
    /// category.
    /// </summary>
    [TestFixture(Enbility)]
    [TestFixture(EVCC)]
    [Category("LocalNetwork")]
    public class ControlBoxConnectsToUsTests(String Implementation) : AControlBoxTests(Implementation)
    {

        #region Data

        /// <summary>
        /// What our charging station keeps to when nobody controls it.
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


        #region TheControlBox_FindsUs_AndLimitsOurChargingStation()

        /// <summary>
        /// The control box finds us by our announcement, connects, and its limit
        /// is in force.
        /// </summary>
        [Test]
        public async Task TheControlBox_FindsUs_AndLimitsOurChargingStation()
        {

            await BeFindable();
            await WatchTheHeartbeat(await BeConnectedAndDiscover());

            await controlBox!.WaitFor("Consumption limit accepted.");

            Assert.Multiple(() => {
                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(system.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(problems,                          Is.Empty);
            });

        }

        #endregion

        #region AfterAPowerFailure_TheControlBoxComesBackByItself()

        /// <summary>
        /// The control box loses its power, and we fall back to our failsafe
        /// limit. When it is back it does not wait for our next announcement: it
        /// asks who is there, we answer, it connects, and its limit applies again.
        /// </summary>
        [Test]
        public async Task AfterAPowerFailure_TheControlBoxComesBackByItself()
        {

            await BeFindable();
            await WatchTheHeartbeat(await BeConnectedAndDiscover());

            await controlBox!.WaitFor("Consumption limit accepted.");

            await LoseTheConnection();

            time.Advance(PowerLimitation.HeartbeatTimeout + TimeSpan.FromSeconds(1));

            Assert.That((await system.Check())?.Transition,  Is.EqualTo(7));
            Assert.That(system.StateMachine.State,           Is.EqualTo(PowerLimitationState.FailsafeState));

            controlBox!.Restart();

            await WatchTheHeartbeat(await BeConnectedAndDiscover());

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

    }

}

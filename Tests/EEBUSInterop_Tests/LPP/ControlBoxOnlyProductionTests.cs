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

using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPP;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// A device which only produces, as an inverter does: it plays LPP and knows
    /// nothing about LPC.
    ///
    /// Only the control box of the fork can limit it. The one of enbility looks
    /// for the scenarios of the wrong use case and sends nothing
    /// (https://github.com/enbility/eebus-go/issues/336).
    /// </summary>
    [TestFixture(EVCC)]
    public class ControlBoxOnlyProductionTests(String Implementation) : AControlBoxTests(Implementation)
    {

        #region Data

        private LPPControllableSystem  system  = null!;

        #endregion

        #region (protected override) AddControllableSystems(Entity) / ControllableSystems

        protected override IEnumerable<APowerLimitationControllableSystem> ControllableSystems
            => system is not null ? [ system ] : [];


        protected override async Task AddControllableSystems(SPINELocalEntity Entity)
        {

            system = new LPPControllableSystem(Entity) {
                         FailsafeLimit            = 1000,
                         FailsafeDurationMinimum  = FailsafeDurationMinimum,
                         ConsumptionNominalMax    = 10000
                     };

            await system.Register();

        }

        #endregion


        #region ADeviceWhichOnlyProduces_IsLimited()

        /// <summary>
        /// The production limit arrives, applies, and no consumption limit is
        /// sent to a device which has none.
        /// </summary>
        [Test]
        public async Task ADeviceWhichOnlyProduces_IsLimited()
        {

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Production limit accepted.");

            Assert.Multiple(() => {
                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(system.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(controlBox.Output,                 Does.Not.Contain("Sending a consumption limit"));
                Assert.That(problems,                          Is.Empty);
            });

        }

        #endregion

    }

}

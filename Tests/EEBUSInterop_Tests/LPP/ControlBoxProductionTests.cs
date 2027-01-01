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
using cloud.charging.open.protocols.EEBUS.SPINE.Model;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPC;
using cloud.charging.open.protocols.EEBUS.UseCases.LPP;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// The control box of eebus-go limits what our charging station feeds into
    /// the grid.
    ///
    /// The other direction of the same cable, and § 9 of the German Renewable
    /// Energy Sources Act rather than § 14a: a bidirectional charging station is
    /// limited in what it takes and in what a car gives back. So it plays the
    /// controllable system of both use cases on one entity, with one load control
    /// feature between them, and the control box writes both limits.
    ///
    /// The control box of enbility needs it to be both. Before it sends a
    /// production limit it asks its *consumption* use case whether there is
    /// anybody to send it to (sendProductionLimit in examples/controlbox/main.go),
    /// so a device which only produces never gets one; see
    /// ControlBoxOnlyProductionTests for the fork, which corrected that. Its two
    /// use cases also learn about a partner
    /// at the same time, in two goroutines. Therefore our charging station offers
    /// LPP only once the control box has recognised it for LPC: in the other
    /// order the production limit would sometimes not come.
    /// </summary>
    [TestFixture(Enbility)]
    [TestFixture(EVCC)]
    public class ControlBoxProductionTests(String Implementation) : AControlBoxTests(Implementation)
    {

        #region Data

        /// <summary>
        /// Two different failsafe limits, so that neither can be mistaken for the
        /// other. Both are positive: of all values of LPP only the limit itself
        /// carries the sign of its direction.
        /// </summary>
        private const    Decimal        FailsafeConsumptionLimit  = 4200;
        private const    Decimal        FailsafeProductionLimit   = 1000;

        private LPCControllableSystem   consumption               = null!;
        private LPPControllableSystem   production                = null!;

        #endregion

        #region (protected override) AddControllableSystems(Entity) / ControllableSystems

        protected override IEnumerable<APowerLimitationControllableSystem> ControllableSystems
        {
            get
            {

                if (consumption is not null)
                    yield return consumption;

                if (production  is not null)
                    yield return production;

            }
        }


        protected override async Task AddControllableSystems(SPINELocalEntity Entity)
        {

            consumption = new LPCControllableSystem(Entity) {
                              FailsafeLimit            = FailsafeConsumptionLimit,
                              FailsafeDurationMinimum  = FailsafeDurationMinimum,
                              ConsumptionNominalMax    = 11000
                          };

            production  = new LPPControllableSystem(Entity) {
                              FailsafeLimit            = FailsafeProductionLimit,
                              FailsafeDurationMinimum  = FailsafeDurationMinimum,
                              ConsumptionNominalMax    = 10000
                          };

            await consumption.Register();

        }

        #endregion

        #region (private) OfferProduction() / LimitOnTheWire()

        /// <summary>
        /// Connect to the control box, and offer the limitation of power
        /// production as soon as it has recognised the one of consumption.
        /// </summary>
        private async Task OfferProduction()
        {

            await WatchTheHeartbeat(await ConnectAndDiscover());

            await controlBox!.WaitFor("Sending a consumption limit in 5s...");

            await production.Register();

            await controlBox!.WaitFor("Sending a production limit in 5s...");

        }


        /// <summary>
        /// The production limit as the control box wrote it, and as everybody who
        /// reads it gets it.
        /// </summary>
        private Decimal? LimitOnTheWire()
        {

            var limitId = production.LoadControl.
                              DataCopy<LoadControlLimitDescriptionListDataType>(PowerLimitation.LimitDescriptionListData)?.
                              LoadControlLimitDescriptionData?.
                              Single(PowerLimitation.Production.IsTheLimit).LimitId;

            return production.LoadControl.
                       DataCopy<LoadControlLimitListDataType>(PowerLimitation.LimitListData)?.
                       LoadControlLimitData?.
                       Single(limit => limit.LimitId == limitId).Value?.Value;

        }

        #endregion


        #region TheControlBox_LimitsWhatWeFeedIn()

        /// <summary>
        /// The control box writes both limits, and each of them applies to its
        /// own direction. The production limit is a negative number on the wire
        /// ([LPP-011]), and 100 watts for whoever has to keep to it.
        /// </summary>
        [Test]
        public async Task TheControlBox_LimitsWhatWeFeedIn()
        {

            await OfferProduction();

            await controlBox!.WaitFor("Production limit accepted.");

            Assert.Multiple(() => {

                Assert.That(LimitOnTheWire(),                       Is.EqualTo(-Limit));

                Assert.That(production. ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(production. ConsumptionLimit.IsActive,  Is.True);
                Assert.That(production. ConsumptionLimit.Duration,  Is.EqualTo(LimitDuration).Within(TimeSpan.FromSeconds(30)));
                Assert.That(production. StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));

                Assert.That(consumption.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(consumption.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(consumption.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));

                Assert.That(problems,                               Is.Empty);

            });

        }

        #endregion

        #region AProductionLimitWeCannotApply_LeavesTheOtherDirectionAlone()

        /// <summary>
        /// We refuse the production limit, the control box gets to know it, and
        /// the consumption limit it wrote to the same feature is still in force.
        /// </summary>
        [Test]
        public async Task AProductionLimitWeCannotApply_LeavesTheOtherDirectionAlone()
        {

            // Asked for the magnitude, and only when the sign was right: without
            // this the test would also pass if we refused every production limit.
            var asked = new List<Decimal>();

            production.CanApplyLimit = value => {
                                           asked.Add(value);
                                           return false;
                                       };

            await OfferProduction();

            var line = await controlBox!.WaitFor("Production limit ");

            Assert.Multiple(() => {

                Assert.That(line,                                   Does.StartWith("Production limit rejected").
                                                                         And.Contain("cannot apply the limit"));
                Assert.That(asked,                                  Is.EqualTo(new[] { Limit }));

                Assert.That(production. ConsumptionLimit.IsActive,  Is.False);
                Assert.That(production. StateMachine.State,         Is.Not.EqualTo(PowerLimitationState.Limited));

                Assert.That(consumption.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(consumption.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));

            });

        }

        #endregion

        #region WhenTheControlBoxDisappears_BothDirectionsFallBack()

        /// <summary>
        /// One control box, one heartbeat, two limits: when it falls silent, both
        /// directions fall back, each to its own failsafe limit.
        /// </summary>
        [Test]
        public async Task WhenTheControlBoxDisappears_BothDirectionsFallBack()
        {

            await OfferProduction();

            await controlBox!.WaitFor("Production limit accepted.");

            await LoseTheConnection();

            time.Advance(PowerLimitation.HeartbeatTimeout);

            foreach (var system in ControllableSystems)
            {
                Assert.That(await system.Check(),       Is.Null,  "120 seconds are still in time.");
                Assert.That(system.StateMachine.State,  Is.EqualTo(PowerLimitationState.Limited));
            }

            time.Advance(TimeSpan.FromSeconds(1));

            foreach (var system in ControllableSystems)
            {
                Assert.That((await system.Check())?.Transition,  Is.EqualTo(7));
                Assert.That(system.StateMachine.Limitation,      Is.EqualTo(PowerLimitationApplied.FailsafeLimit));
                Assert.That(system.ConsumptionLimit.IsActive,    Is.False, "The limit of the control box is no longer the one in force (rule 009).");
            }

            Assert.Multiple(() => {
                Assert.That(consumption.FailsafeLimit,  Is.EqualTo(FailsafeConsumptionLimit));
                Assert.That(production. FailsafeLimit,  Is.EqualTo(FailsafeProductionLimit));
                Assert.That(problems,                   Is.EqualTo(new[] { ConnectionEnded }));
            });

        }

        #endregion

    }

}

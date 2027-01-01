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

using System.Collections.Concurrent;

using NUnit.Framework;

using cloud.charging.open.protocols.EEBUS.SHIP;
using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPC;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// We know the SKI of the control box and nothing else: where it is we learn
    /// from its mDNS announcement, and we connect to it, again after it was gone.
    ///
    /// Here we read the announcement of a foreign implementation. It is not told
    /// where we are, as in the other tests: we announce nothing.
    ///
    /// It needs a network interface which carries multicast, hence the second
    /// category.
    /// </summary>
    [TestFixture(Enbility)]
    [TestFixture(EVCC)]
    [Category("LocalNetwork")]
    public class WeFindTheControlBoxTests(String Implementation) : AControlBoxTests(Implementation)
    {

        #region Data

        private readonly SHIPMDNSDiscovery                               search     = new ();

        /// <summary>
        /// The latest announcement of everybody. Not by name, as in the discovery:
        /// both control boxes call themselves "Demo-ControlBox-123456789", and
        /// another one may be running on this network.
        /// </summary>
        private readonly ConcurrentDictionary<SKI, SHIPServiceInstance>  announced  = new ();

        private LPCControllableSystem                                    system     = null!;

        #endregion

        #region (protected override) WhereOthersAre / AddControllableSystems(Entity) / ControllableSystems

        protected override ISHIPDiscovery? WhereOthersAre
            => search;


        protected override IEnumerable<APowerLimitationControllableSystem> ControllableSystems
            => system is not null ? [ system ] : [];


        protected override async Task AddControllableSystems(SPINELocalEntity Entity)
        {

            system = new LPCControllableSystem(Entity) {
                         FailsafeLimit            = 4200,
                         FailsafeDurationMinimum  = FailsafeDurationMinimum,
                         ConsumptionNominalMax    = 11000
                     };

            await system.Register();

        }

        #endregion

        #region StopSearching()

        [TearDown]
        public async Task StopSearching()
        {
            await search.DisposeAsync();
        }

        #endregion


        #region WeFindTheControlBox_AndDoSoAgainAfterAPowerFailure()

        [Test]
        public async Task WeFindTheControlBox_AndDoSoAgainAfterAPowerFailure()
        {

            endpoint.Reconnector.OnAttemptFailed += (_, _, reason) => TestContext.Out.WriteLine($"Attempt failed: {reason}");

            endpoint.Reconnector.KeepConnectedTo(controlBox!.SKI);

            search.OnServiceDiscovered += service => announced[service.SKI] = service;

            await search.StartSearchAsync();

            await WatchTheHeartbeat(await Discover());
            await controlBox!.WaitFor("Consumption limit accepted.");

            // A name ending in ".local" would do on this very machine, but not for
            // a control box somewhere else.
            Assert.That(announced[controlBox.SKI].Addresses,
                        Is.Not.Empty,
                        "We do not know its address.");

            await LoseTheConnection();

            controlBox!.Restart();

            await WatchTheHeartbeat(await Discover());
            await controlBox!.WaitFor("Consumption limit accepted.");

            Assert.Multiple(() => {
                Assert.That(system.StateMachine.State,         Is.EqualTo(PowerLimitationState.Limited));
                Assert.That(system.ConsumptionLimit.Value,     Is.EqualTo(Limit));
                Assert.That(system.ConsumptionLimit.IsActive,  Is.True);
                Assert.That(problems,                          Is.EqualTo(new[] { ConnectionEnded }));
            });

        }

        #endregion

    }

}

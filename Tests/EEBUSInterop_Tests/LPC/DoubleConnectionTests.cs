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

using System.Diagnostics;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Hermod;

using cloud.charging.open.protocols.EEBUS.SHIP;
using cloud.charging.open.protocols.EEBUS.SPINE;
using cloud.charging.open.protocols.EEBUS.SPINE.Model;
using cloud.charging.open.protocols.EEBUS.UseCases.LimitationOfPower;
using cloud.charging.open.protocols.EEBUS.UseCases.LPC;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// The control box and our charging station connect to each other, and there
    /// are two connections where there should be one (SHIP TS 1.0.1, chapter
    /// 12.2.2).
    ///
    /// What matters is that both sides drop the same one. If they do not, each
    /// closes the connection the other one has kept, and nothing is left. As both
    /// would come back later, "the limit arrived in the end" is not enough: these
    /// tests ask whether one of the two connections survived.
    ///
    /// Who has to resolve it depends on whose SKI is the bigger one, so there is
    /// everything twice.
    /// </summary>
    [TestFixture(Enbility, true)]
    [TestFixture(Enbility, false)]
    [TestFixture(EVCC,     true)]
    [TestFixture(EVCC,     false)]
    [Category("LocalNetwork")]
    public class DoubleConnectionTests(String   Implementation,
                                       Boolean  WeHaveTheBiggerSKI) : AControlBoxTests(Implementation)
    {

        #region Data

        /// <summary>
        /// How long the side with the smaller SKI waits for the other one to close
        /// a connection is 3 seconds, and the control box sends its limit after 5.
        /// </summary>
        private static readonly TimeSpan      Settled  = TimeSpan.FromSeconds(6);

        private LPCControllableSystem         system   = null!;

        private readonly List<SHIPConnection>     opened     = [];

        /// <summary>
        /// How many connections have completed their handshake, and the device
        /// SPINE knows for each of them.
        /// </summary>
        private          Int32                    completed;
        private readonly List<SPINERemoteDevice>  greeted    = [];

        #endregion

        #region (protected override) OurSKIIsBigger / AddControllableSystems(Entity) / ControllableSystems

        protected override Boolean? OurSKIIsBigger
            => WeHaveTheBiggerSKI;


        protected override IEnumerable<APowerLimitationControllableSystem> ControllableSystems
            => system is not null ? [ system ] : [];


        protected override async Task AddControllableSystems(SPINELocalEntity Entity)
        {

            node.OnNewConnection += (_, connection) => {
                                        lock (opened)
                                        {
                                            opened.Add(connection);
                                        }
                                    };

            node. OnConnected     += (_, _)            => Interlocked.Increment(ref completed);

            spine.OnConnected     += (_, remoteDevice) => {
                                         lock (greeted)
                                         {
                                             greeted.Add(remoteDevice);
                                         }
                                     };

            system = new LPCControllableSystem(Entity) {
                         FailsafeLimit            = 4200,
                         FailsafeDurationMinimum  = FailsafeDurationMinimum,
                         ConsumptionNominalMax    = 11000
                     };

            await system.Register();

        }

        #endregion


        #region OneAfterTheOther_TheSecondConnectionIsKept()

        /// <summary>
        /// The control box is connected to us and working, and we connect to it
        /// nevertheless.
        /// </summary>
        [Test]
        public async Task OneAfterTheOther_TheSecondConnectionIsKept()
        {

            await BeFindable();
            await BeConnectedAndDiscover();

            await ConnectToTheControlBox();

            await OneConnectionIsLeft(SHIPRoles.Client);

        }

        #endregion

        #region AtTheSameTime_OneConnectionIsKept()

        /// <summary>
        /// The control box is about to connect to us, and we connect to it. When
        /// our connection exists, the one of the control box goes on.
        ///
        /// If the control box has the bigger SKI it notices during our TLS
        /// handshake that it has an attempt of its own under way and gives it up.
        /// Otherwise it is up to us, and its connection is the more recent one.
        /// </summary>
        [Test]
        public async Task AtTheSameTime_OneConnectionIsKept()
        {

            await endpoint.StartAsync();

            await using var relay = new HoldingTCPRelay(endpoint.TCPPort.ToUInt16());

            await BeFindable(relay.TCPPort);
            await relay.Held.WaitAsync(Patience);

            await ConnectToTheControlBox();

            relay.Release();

            await OneConnectionIsLeft(WeHaveTheBiggerSKI ? SHIPRoles.Server : SHIPRoles.Client);

        }

        #endregion


        #region (private) ConnectToTheControlBox() / OneConnectionIsLeft(ExpectedRole)

        private Task ConnectToTheControlBox()

            => endpoint.ConnectToAsync("127.0.0.1", IPPort.Parse(controlBox!.TCPPort));


        /// <summary>
        /// Of the two connections exactly one is left, it is the expected one, and
        /// the control box controls us through it.
        /// </summary>
        /// <param name="ExpectedRole">What we are on the connection which is to survive.</param>
        private async Task OneConnectionIsLeft(SHIPRoles ExpectedRole)
        {

            // The control box sends its limit five seconds after it has found us,
            // and we only listen to it once we have seen its heartbeat.
            await Until(() => Left(ExpectedRole) && EnergyGuard is not null, Settled);

            Assert.That(Left(ExpectedRole),  Is.True,      $"There should be one connection, with us as the {ExpectedRole}. {History}");
            Assert.That(EnergyGuard,         Is.Not.Null,  $"The control box was not discovered. {History}");

            await WatchTheHeartbeat(EnergyGuard!);

            await Until(() => system.StateMachine.State == PowerLimitationState.Limited, Patience);

            Assert.That(system.StateMachine.State,  Is.EqualTo(PowerLimitationState.Limited),  History);

            // Later than either side would have cleaned up after the other.
            await Task.Delay(Settled);

            Assert.That(Left(ExpectedRole),  Is.True,                    $"It did not stay that way. {History}");
            Assert.That(Opened.Length,       Is.LessThanOrEqualTo(2),    $"Somebody had to connect again. {History}");
            Assert.That(Opened.Count(connection => !connection.IsClosed), Is.EqualTo(1), History);

            await WatchTheHeartbeat(EnergyGuard!);

            Assert.That(problems.Where(problem => problem != ConnectionEnded), Is.Empty);

        }

        #endregion

        #region (private) Opened / Left(Role) / EnergyGuard / Until(Condition, Timeout) / History

        private SHIPConnection[] Opened
        {
            get
            {
                lock (opened)
                {
                    return [.. opened];
                }
            }
        }

        private Boolean Left(SHIPRoles Role)

            => node.Connections.ToArray() is [ var connection ] &&
               connection.Role  == Role &&
               connection.State == SHIPMessageExchangeStates.SmeStateComplete &&
               Opened.All(other => ReferenceEquals(other, connection) || other.IsClosed);

        /// <summary>
        /// The energy guard as we know it through the most recent connection.
        ///
        /// SPINE says goodbye to the device of the older one first, which takes a
        /// moment. Until then the energy guard we know is the one behind a closed
        /// connection, and whoever asks it something waits in vain.
        /// </summary>
        private SPINERemoteEntity? EnergyGuard
        {
            get
            {
                lock (greeted)
                {
                    return greeted.Count > 0 && greeted.Count == Volatile.Read(ref completed)
                               ? greeted[^1].Entities.FirstOrDefault(entity => entity.EntityType == EntityTypeType.GridGuard)
                               : null;
                }
            }
        }

        private static async Task Until(Func<Boolean>  Condition,
                                        TimeSpan       Timeout)
        {

            var stopwatch = Stopwatch.StartNew();

            while (!Condition() && stopwatch.Elapsed < Timeout)
                await Task.Delay(50);

        }

        /// <summary>
        /// What happened, for whoever has to find out why a test failed.
        /// </summary>
        private String History

            => String.Join(
                   Environment.NewLine,
                   [ $"{TestContext.CurrentContext.Test.FullName}: we have the {(WeHaveTheBiggerSKI ? "bigger" : "smaller")} SKI",
                     .. Opened.Select(connection => $"We are the {connection.Role}: {connection.State}{(connection.IsClosed ? ", closed" : "")} {connection.Error}"),
                     $"in use: {String.Join(", ", node.Connections.Select(connection => connection.Role))}",
                     .. problems,
                     GoPeer.WithoutKeys(controlBox!.Output) ]
               );

        #endregion

    }

}

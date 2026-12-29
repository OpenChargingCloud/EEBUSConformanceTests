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

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using NUnit.Framework;

using cloud.charging.open.protocols.EEBUS.SHIP;

#endregion

namespace cloud.charging.open.protocols.EEBUS.Interop.tests
{

    /// <summary>
    /// An example program of a Go reference implementation, running as a process
    /// of its own.
    ///
    /// It is compiled first and then started, rather than "go run": that puts
    /// the program below a process which does not pass a signal on, and leaves
    /// it running - and holding its port - when the test is over.
    ///
    /// What the program prints is the only thing it tells us, so everything it
    /// prints is kept: a test waits for a line of it, and a test which fails
    /// shows all of it.
    /// </summary>
    public sealed class GoPeer : IAsyncDisposable
    {

        #region Data

        /// <summary>
        /// The first build of a run has to download the modules the peer needs.
        /// </summary>
        public static readonly TimeSpan  BuildTimeout  = TimeSpan.FromMinutes(5);

        private static readonly ConcurrentDictionary<String, Lazy<Task<String>>>  builds  = new ();

        private static readonly Lazy<DirectoryInfo>  buildDirectory  = new (() => Directory.CreateTempSubdirectory("eebus-go-peers-"));

        private readonly String        executable;
        private readonly String[]      arguments;
        private readonly List<String>  output         = [];

        private          Process       process;
        private          String[]      identityFiles  = [];
        private          Int32         waitedUntil;

        #endregion

        #region Properties

        /// <summary>
        /// The TCP port the peer was told to listen on.
        /// </summary>
        public UInt16            TCPPort        { get; }

        /// <summary>
        /// The certificate the peer made for itself and printed.
        /// </summary>
        public X509Certificate2  Certificate    { get; private set; } = null!;

        /// <summary>
        /// The subject key identifier within this certificate.
        /// </summary>
        public SKI               SKI            { get; private set; }

        /// <summary>
        /// Everything the peer has printed so far.
        /// </summary>
        public String            Output
        {
            get
            {
                lock (output)
                {
                    return String.Join(Environment.NewLine, output);
                }
            }
        }

        #endregion

        #region (private) Constructor(s)

        private GoPeer(String    Executable,
                       UInt16    TCPPort,
                       String[]  Arguments)
        {

            this.executable  = Executable;
            this.TCPPort     = TCPPort;
            this.arguments   = Arguments;
            this.process     = StartProcess(Arguments);

        }

        #endregion

        #region (private) StartProcess(Arguments) / Printed(Line)

        private Process StartProcess(IEnumerable<String> Arguments)
        {

            var startInfo  = new ProcessStartInfo(executable) {
                                RedirectStandardOutput  = true,
                                RedirectStandardError   = true,
                                UseShellExecute         = false,
                                CreateNoWindow          = true
                            };

            foreach (var argument in Arguments)
                startInfo.ArgumentList.Add(argument);

            var newProcess = new Process { StartInfo = startInfo };

            newProcess.OutputDataReceived += (_, e) => Printed(e.Data);
            newProcess.ErrorDataReceived  += (_, e) => Printed(e.Data);

            newProcess.Start();
            newProcess.BeginOutputReadLine();
            newProcess.BeginErrorReadLine();

            return newProcess;

        }

        private void Printed(String? Line)
        {
            if (Line is not null)
                lock (output)
                {
                    output.Add(Line);
                }
        }

        #endregion


        #region (static) Start(Module, Package, Arguments)

        /// <summary>
        /// Compile and start an example of a Go reference implementation which
        /// makes its own certificate, and wait until it has told us which.
        ///
        /// A foreign certificate is a part of the test: it was made by another
        /// implementation, by other rules, and our side has to find the subject
        /// key identifier in it.
        /// </summary>
        /// <param name="Module">The submodule it belongs to.</param>
        /// <param name="Package">The package below that submodule, e.g. "./examples/controlbox".</param>
        /// <param name="Arguments">Its command line, given the TCP port it shall listen on.</param>
        public static async Task<GoPeer> Start(DirectoryInfo                Module,
                                               String                       Package,
                                               Func<UInt16, String[]>       Arguments)
        {

            var executable  = await builds.GetOrAdd(
                                        $"{Module.FullName} {Package}",
                                        _ => new Lazy<Task<String>>(() => Build(Module, Package))
                                    ).Value;

            var tcpPort     = FreeTCPPort();
            var peer        = new GoPeer(executable, tcpPort, Arguments(tcpPort));

            try
            {

                await peer.WaitFor("-----END CERTIFICATE-----", TimeSpan.FromSeconds(20));

                var printed        = peer.Output;
                var begin          = printed.IndexOf("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal);

                peer.Certificate   = X509Certificate2.CreateFromPem(printed.AsSpan(begin));

                Assert.That(SHIPCertificates.TryGetSKI(peer.Certificate, out var ski, out var error), Is.True, error);

                peer.SKI           = ski;

                return peer;

            }
            catch
            {
                await peer.DisposeAsync();
                throw;
            }

        }

        #endregion

        #region (private static) Build(Module, Package)

        private static async Task<String> Build(DirectoryInfo  Module,
                                                String         Package)
        {

            // The module is part of the name: a fork has the same examples as the
            // original, and one would overwrite the other.
            var executable  = Path.Combine(
                                  buildDirectory.Value.FullName,
                                  $"{Module.Name}-{Path.GetFileName(Package)}{(OperatingSystem.IsWindows() ? ".exe" : "")}"
                              );

            var startInfo   = new ProcessStartInfo("go") {
                                  WorkingDirectory        = Module.FullName,
                                  RedirectStandardOutput  = true,
                                  RedirectStandardError   = true,
                                  UseShellExecute         = false,
                                  CreateNoWindow          = true
                              };

            foreach (var argument in new[] { "build", "-o", executable, Package })
                startInfo.ArgumentList.Add(argument);

            using var process  = Process.Start(startInfo)
                                     ?? throw new InvalidOperationException("Could not start 'go build'.");
            using var timeout  = new CancellationTokenSource(BuildTimeout);

            var standardOutput = process.StandardOutput.ReadToEndAsync();
            var standardError  = process.StandardError. ReadToEndAsync();

            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                throw new TimeoutException($"'go build {Package}' did not finish within {BuildTimeout}.");
            }

            return process.ExitCode == 0
                       ? executable
                       : throw new InvalidOperationException(
                             $"'go build {Package}' failed:{Environment.NewLine}{await standardOutput}{await standardError}"
                         );

        }

        #endregion

        #region (static) DeleteBuilds()

        /// <summary>
        /// Delete the programs which were compiled for this test run.
        /// </summary>
        public static void DeleteBuilds()
        {
            if (buildDirectory.IsValueCreated)
                buildDirectory.Value.Delete(recursive: true);
        }

        #endregion

        #region (private static) FreeTCPPort()

        /// <summary>
        /// The peer wants to be told a port and does not say which one it got
        /// when it is told 0, so one is looked up for it. Somebody else could
        /// take it in between - which the peer would then report.
        /// </summary>
        private static UInt16 FreeTCPPort()
        {

            using var listener = new TcpListener(IPAddress.Loopback, 0);

            listener.Start();

            return (UInt16) ((IPEndPoint) listener.LocalEndpoint).Port;

        }

        #endregion


        #region WaitFor(Text, Timeout = null)

        /// <summary>
        /// Wait until the peer prints a line containing the given text, and
        /// return that line. Lines before the one which was waited for last are
        /// not looked at again, so waiting for two things also asserts their
        /// order.
        /// </summary>
        /// <param name="Text">What to wait for.</param>
        /// <param name="Timeout">For how long, 30 seconds by default.</param>
        public async Task<String> WaitFor(String     Text,
                                          TimeSpan?  Timeout   = null)
        {

            var timeout    = Timeout ?? TimeSpan.FromSeconds(30);
            var stopwatch  = Stopwatch.StartNew();

            while (true)
            {

                // Asked before looking: what the peer printed before it ended is
                // still looked at.
                var hasExited = process.HasExited;

                lock (output)
                {
                    for (; waitedUntil < output.Count; waitedUntil++)
                        if (output[waitedUntil].Contains(Text, StringComparison.Ordinal))
                            return output[waitedUntil++];
                }

                if (hasExited)
                    throw new InvalidOperationException(
                        $"The Go peer ended with exit code {process.ExitCode} before it printed '{Text}':{Environment.NewLine}{WithoutKeys(Output)}"
                    );

                if (stopwatch.Elapsed > timeout)
                    throw new TimeoutException(
                        $"The Go peer did not print '{Text}' within {timeout}:{Environment.NewLine}{WithoutKeys(Output)}"
                    );

                await Task.Delay(50);

            }

        }

        #endregion

        #region (static) WithoutKeys(Output)

        /// <summary>
        /// What the peer printed without the private key it also prints. The key
        /// is worthless once the process has ended, but nothing which looks like
        /// a private key belongs into a public CI log.
        /// </summary>
        /// <param name="Output">What a peer printed.</param>
        public static String WithoutKeys(String Output)
        {

            var result  = new StringBuilder();
            var within  = false;

            foreach (var line in Output.Split('\n').Select(line => line.TrimEnd('\r')))
            {

                if (line.StartsWith("-----BEGIN", StringComparison.Ordinal))
                    within = true;

                if (!within)
                    result.AppendLine(line);

                if (line.StartsWith("-----END",   StringComparison.Ordinal))
                    within = false;

            }

            return result.ToString();

        }

        #endregion


        #region Kill() / Restart()

        /// <summary>
        /// End the peer, whatever it is doing. It does not get to say goodbye:
        /// for whoever is connected to it, this is a power failure.
        /// </summary>
        public async Task Kill()
        {

            try
            {

                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);

                await process.WaitForExitAsync();

            }
            catch (InvalidOperationException)
            {
                // It ended by itself in between.
            }

        }


        /// <summary>
        /// Start a peer again which was killed: on the same port and as the same
        /// device, so with the certificate it had made for itself. Without it, it
        /// would be a stranger nobody trusts.
        ///
        /// Its output goes on where it had ended.
        /// </summary>
        public void Restart()
        {

            if (!process.HasExited)
                throw new InvalidOperationException("The Go peer is still running.");

            if (identityFiles.Length == 0)
            {

                var path       = Path.Combine(buildDirectory.Value.FullName, SKI.ToString());

                // The directory is readable for nobody else, and this key is of
                // no use to anybody once the test is over.
                identityFiles  = [ path + ".crt", path + ".key" ];

                File.WriteAllText(identityFiles[0], PrintedPEM("CERTIFICATE"));
                File.WriteAllText(identityFiles[1], PrintedPEM("EC PRIVATE KEY"));

            }

            process.Dispose();
            process = StartProcess([ .. arguments, "-certpath", identityFiles[0], "-keypath", identityFiles[1] ]);

        }


        private String PrintedPEM(String Label)
        {

            var printed  = Output;
            var end      = $"-----END {Label}-----";
            var from     = printed.IndexOf($"-----BEGIN {Label}-----", StringComparison.Ordinal);
            var to       = printed.IndexOf(end,                        StringComparison.Ordinal);

            return from >= 0 && to > from
                       ? printed[from..(to + end.Length)] + "\n"
                       : throw new InvalidOperationException($"The Go peer did not print a {Label}.");

        }

        #endregion


        #region DisposeAsync()

        /// <summary>
        /// End the peer, and show what it had to say.
        /// </summary>
        public async ValueTask DisposeAsync()
        {

            await Kill();

            TestContext.Out.WriteLine($"--- {Path.GetFileName(executable)} ---");
            TestContext.Out.WriteLine(WithoutKeys(Output));

            foreach (var identityFile in identityFiles)
                File.Delete(identityFile);

            process.     Dispose();
            Certificate?.Dispose();

        }

        #endregion

    }

}

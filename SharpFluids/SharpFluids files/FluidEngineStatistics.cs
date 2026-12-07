using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace SharpFluids
{
    /// <summary>
    /// How often one fluid was calculated by each engine since the process started (or since <see cref="FluidEngineStatistics.Reset"/>)
    /// </summary>
    public sealed class FluidEngineCounts
    {
        /// <summary>Calls to CoolProp's update: the Update* methods and the saturation lookups (Tsat, GetSatTemperature, GasDensity, ...)</summary>
        public long CoolPropUpdates { get; }

        /// <summary>CoolProp states created (each costs time under the global CoolProp lock and native memory)</summary>
        public long CoolPropStatesCreated { get; }

        /// <summary>Updates done by EngineeringFluids</summary>
        public long EngineeringFluidsUpdates { get; }

        /// <summary>
        /// Updates EngineeringFluids has the fluid for but could not do, so CoolProp was asked instead.
        /// Most are inputs outside the fluid's range, which CoolProp cannot do either
        /// </summary>
        public long EngineeringFluidsFallbacks { get; }

        /// <summary>The fallbacks CoolProp could do: where EngineeringFluids is missing something CoolProp has</summary>
        public long EngineeringFluidsFallbacksSolvedByCoolProp { get; }

        internal FluidEngineCounts(long coolPropUpdates, long coolPropStatesCreated, long engineeringFluidsUpdates, long engineeringFluidsFallbacks, long engineeringFluidsFallbacksSolvedByCoolProp)
        {
            CoolPropUpdates = coolPropUpdates;
            CoolPropStatesCreated = coolPropStatesCreated;
            EngineeringFluidsUpdates = engineeringFluidsUpdates;
            EngineeringFluidsFallbacks = engineeringFluidsFallbacks;
            EngineeringFluidsFallbacksSolvedByCoolProp = engineeringFluidsFallbacksSolvedByCoolProp;
        }

        public override string ToString() =>
            $"CoolProp updates {CoolPropUpdates}, CoolProp states {CoolPropStatesCreated}, EngineeringFluids updates {EngineeringFluidsUpdates}, fallbacks {EngineeringFluidsFallbacks} ({EngineeringFluidsFallbacksSolvedByCoolProp} solved by CoolProp)";
    }

    /// <summary>
    /// Counts, for the whole process, which engine calculated what: CoolProp (the native DLL) or EngineeringFluids (managed).<br></br>
    /// Use it to see what still reaches CoolProp, fx in a test: <c>Assert.AreEqual(0, FluidEngineStatistics.CoolPropUpdates)</c>.<br></br>
    /// Fluids are named as CoolProp writes them: "HEOS::WATER", "INCOMP::MEG".
    /// </summary>
    public static class FluidEngineStatistics
    {
        private sealed class Counter
        {
            public long CoolPropUpdates, CoolPropStatesCreated, EngineeringFluidsUpdates, EngineeringFluidsFallbacks, EngineeringFluidsFallbacksSolvedByCoolProp;
        }

        private const string Unknown = "(unknown)";
        private static readonly ConcurrentDictionary<string, Counter> Counters = new(StringComparer.OrdinalIgnoreCase);

        private static Counter For(string? fluid) => Counters.GetOrAdd(fluid ?? Unknown, _ => new Counter());

        internal static string Name(string? backend, string? fluid) => $"{backend}::{fluid}";

        internal static void CoolPropUpdate(string? fluid) => Interlocked.Increment(ref For(fluid).CoolPropUpdates);
        internal static void CoolPropStateCreated(string? fluid) => Interlocked.Increment(ref For(fluid).CoolPropStatesCreated);
        internal static void EngineeringFluidsUpdate(string? fluid) => Interlocked.Increment(ref For(fluid).EngineeringFluidsUpdates);
        internal static void EngineeringFluidsFallback(string? fluid) => Interlocked.Increment(ref For(fluid).EngineeringFluidsFallbacks);
        internal static void EngineeringFluidsFallbackSolvedByCoolProp(string? fluid) => Interlocked.Increment(ref For(fluid).EngineeringFluidsFallbacksSolvedByCoolProp);

        /// <summary>Calls to CoolProp's update, all fluids</summary>
        public static long CoolPropUpdates => Sum(c => c.CoolPropUpdates);

        /// <summary>CoolProp states created, all fluids</summary>
        public static long CoolPropStatesCreated => Sum(c => c.CoolPropStatesCreated);

        /// <summary>Updates done by EngineeringFluids, all fluids</summary>
        public static long EngineeringFluidsUpdates => Sum(c => c.EngineeringFluidsUpdates);

        /// <summary>Updates that EngineeringFluids could not do and CoolProp was asked for instead, all fluids</summary>
        public static long EngineeringFluidsFallbacks => Sum(c => c.EngineeringFluidsFallbacks);

        /// <summary>The fallbacks CoolProp could do, all fluids: where EngineeringFluids is missing something CoolProp has</summary>
        public static long EngineeringFluidsFallbacksSolvedByCoolProp => Sum(c => c.EngineeringFluidsFallbacksSolvedByCoolProp);

        /// <summary>The counts per fluid ("HEOS::WATER", "INCOMP::MEG", ...) as they are now</summary>
        public static IReadOnlyDictionary<string, FluidEngineCounts> ByFluid()
        {
            var result = new Dictionary<string, FluidEngineCounts>(StringComparer.OrdinalIgnoreCase);

            foreach (KeyValuePair<string, Counter> pair in Counters)
            {
                Counter c = pair.Value;
                result[pair.Key] = new FluidEngineCounts(
                    Interlocked.Read(ref c.CoolPropUpdates),
                    Interlocked.Read(ref c.CoolPropStatesCreated),
                    Interlocked.Read(ref c.EngineeringFluidsUpdates),
                    Interlocked.Read(ref c.EngineeringFluidsFallbacks),
                    Interlocked.Read(ref c.EngineeringFluidsFallbacksSolvedByCoolProp));
            }

            return result;
        }

        /// <summary>Start counting from zero again</summary>
        public static void Reset() => Counters.Clear();

        private static long Sum(Func<Counter, long> select)
        {
            long sum = 0;
            foreach (KeyValuePair<string, Counter> pair in Counters)
                sum += select(pair.Value);
            return sum;
        }
    }
}

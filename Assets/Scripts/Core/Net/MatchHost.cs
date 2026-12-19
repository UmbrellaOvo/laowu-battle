using System;
using System.Collections.Generic;

namespace LaoWu.Core.Net
{
    /// <summary>
    /// Host side of an official match: owns the authoritative Simulation and pumps
    /// snapshots / events / results to connected clients through NetServer.
    /// </summary>
    public sealed class MatchHost : IDisposable
    {
        public NetServer Server { get; }
        public Simulation Sim { get; }
        public MatchConfig Config { get; }

        private int _sentEvents;
        private bool _endSent;

        public MatchHost(NetServer server, MatchConfig cfg, string[] playerNames)
        {
            Server = server;
            Config = cfg;
            Sim = new Simulation(cfg, playerNames);
            Server.SendMatchStart(cfg, Sim.Cats, Sim.Props);
        }

        /// <summary>Apply the latest UDP inputs from connected clients (call before Sim.Step).</summary>
        public void ApplyNetInputs()
        {
            Server.ApplyInputsTo(Sim);
        }

        /// <summary>Broadcast new events / result / snapshot (call after Sim.Step).</summary>
        public void AfterSimStep()
        {
            if (_sentEvents < Sim.Events.Count)
            {
                Server.BroadcastEvents(Sim.Events, _sentEvents);
                _sentEvents = Sim.Events.Count;
            }
            if (Sim.Result.Ended && !_endSent)
            {
                _endSent = true;
                Server.BroadcastMatchEnd(Sim.Result);
            }
            Server.SendSnapshot(SnapshotCodec.Encode(Sim));
        }

        /// <summary>Drain host-side notices (joins / leaves) for the HUD feed.</summary>
        public List<string> DrainNotices()
        {
            var list = new List<string>();
            string s;
            while (Server.HostNotices.TryDequeue(out s)) list.Add(s);
            return list;
        }

        public void Dispose()
        {
            Server.Dispose();
        }
    }
}

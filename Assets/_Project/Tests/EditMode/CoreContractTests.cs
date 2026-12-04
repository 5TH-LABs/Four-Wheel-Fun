using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FWF.Core;

namespace FWF.Tests.EditMode
{
    /// <summary>The names teammates build against: every event delivers its data to its own subscribers.</summary>
    public class CoreContractTests
    {
        [Test]
        public void RaiseNoise_DeliversPositionAndRadius()
        {
            var events = new GameEvents();
            NoiseEvent heard = default;
            events.NoiseEmitted += noise => heard = noise;

            events.RaiseNoise(new NoiseEvent(new Vector3(1f, 2f, 3f), 8f));

            Assert.AreEqual(new Vector3(1f, 2f, 3f), heard.Position);
            Assert.AreEqual(8f, heard.Radius);
        }

        [Test]
        public void Raise_WithNoSubscribers_DoesNotThrow()
        {
            var events = new GameEvents();

            Assert.DoesNotThrow(() => RaiseAll(events));
        }

        [Test]
        public void EachRaise_ReachesOnlyItsOwnEvent_WithItsData()
        {
            var events = new GameEvents();
            var log = new List<string>();
            events.NoiseEmitted += n => log.Add($"noise {n.Radius}");
            events.TraceChanged += value => log.Add($"trace {value}");
            events.TraceTriggered += at => log.Add($"triggered {at.x}");
            events.AlertChanged += level => log.Add($"alert {level}");
            events.CreatureStateChanged += (state, at) => log.Add($"creature {state} {at.x}");
            events.PartCollected += id => log.Add($"part {id}");
            events.MessageRequested += m => log.Add($"message {m.Text} {m.Level}");
            events.PlayerHit += () => log.Add("hit");
            events.PlayerDowned += () => log.Add("downed");
            events.GameWon += () => log.Add("won");
            events.InteractionChanged += (prompt, progress) => log.Add($"use {prompt} {progress}");

            RaiseAll(events);

            CollectionAssert.AreEqual(new[]
            {
                "noise 3", "trace 5", "triggered 7", "alert 2", "creature Chase 9",
                "part coil", "message help Partial", "hit", "downed", "won", "use Pull 1"
            }, log);
        }

        static void RaiseAll(GameEvents events)
        {
            events.RaiseNoise(new NoiseEvent(Vector3.zero, 3f));
            events.RaiseTraceChanged(5f);
            events.RaiseTraceTriggered(new Vector3(7f, 0f, 0f));
            events.RaiseAlertChanged(2);
            events.RaiseCreatureStateChanged(CreatureState.Chase, new Vector3(9f, 0f, 0f));
            events.RaisePartCollected("coil");
            events.RaiseMessageRequested(new MessageRequest("help", MessageLevel.Partial));
            events.RaisePlayerHit();
            events.RaisePlayerDowned();
            events.RaiseGameWon();
            events.RaiseInteractionChanged("Pull", 1f);
        }
    }
}

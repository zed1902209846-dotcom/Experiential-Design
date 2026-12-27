using System;
using System.Collections.Generic;
using UnityEngine;

namespace SolarSystemAR
{
    /// One candidate per directly tracked card, in acquisition order. Only confirmed
    /// cards reach the model, annotations, quiz, lighting and comparison UI.
    public sealed class CardTrackingFilter
    {
        const float ConfirmationSeconds = .3f;
        const float LossGraceSeconds = .2f;
        const float CardWidth = .06f; // All ScanScene image targets use 60 mm.
        const float CenterTolerance = .4f * CardWidth;

        sealed class Candidate
        {
            public string name;
            public Transform anchor;
            public ScanPlanetContent content;
            public Vector3 center;
            public float elapsed;
            public bool accepted;
            public float grace;
            public string blockedBy;
        }

        readonly List<Candidate> candidates = new List<Candidate>();
        public event Action<string, ScanPlanetContent> Found;
        public event Action<string, ScanPlanetContent> Lost;

        public void Begin(string name, Transform anchor, ScanPlanetContent content)
        {
            foreach (var card in candidates)
                if (card.anchor == anchor && card.name == name)
                {
                    card.grace = 0f;
                    return;
                }
            candidates.Add(new Candidate { name = name, anchor = anchor, content = content });
        }

        public void End(string name, Transform anchor, bool allowGrace = false)
        {
            for (int i = candidates.Count - 1; i >= 0; --i)
            {
                var card = candidates[i];
                if (card.anchor != anchor || card.name != name) continue;
                if (allowGrace && card.accepted)
                {
                    if (card.grace <= 0f) card.grace = LossGraceSeconds;
                    return;
                }
                candidates.RemoveAt(i);
                Reset(card);
            }
        }

        public void Clear() => candidates.Clear();

        public void Tick(Transform camera, float deltaTime)
        {
            for (int i = candidates.Count - 1; i >= 0; --i)
            {
                var held = candidates[i];
                if (held.grace <= 0f) continue;
                held.grace -= deltaTime;
                if (held.grace > .00001f && held.anchor != null) continue;
                candidates.RemoveAt(i);
                Reset(held);
            }
            if (candidates.Count == 0 || camera == null) return;
            // Sample all original image anchors after Vuforia has updated the poses.
            // A user may have dragged or scaled the rendered planet independently.
            foreach (var card in candidates)
            {
                card.center = card.anchor == null ? Vector3.zero : camera.InverseTransformPoint(card.anchor.position);
                if (card.center.z <= 0) Reset(card);
            }

            // Existing locks win. If two locks converge, keep the older one.
            for (int i = 0; i < candidates.Count; ++i)
            {
                var card = candidates[i];
                if (!card.accepted) continue;
                for (int j = 0; j < i; ++j)
                    if (candidates[j].accepted && SameLocation(card.center, candidates[j].center))
                    {
                        Reset(card);
                        break;
                    }
            }
            foreach (var card in candidates)
            {
                if (card.accepted || card.grace > 0f || card.center.z <= 0) continue;
                string blocker = null;
                foreach (var other in candidates)
                    if (other.accepted && SameLocation(card.center, other.center))
                    {
                        blocker = other.name;
                        break;
                    }
                if (blocker != null)
                {
                    if (blocker != card.blockedBy)
                        Debug.Log($"[CardScan] suppressed {card.name} near {blocker}");
                    card.blockedBy = blocker;
                    card.elapsed = 0;
                    continue;
                }
                card.blockedBy = null;
                // A long frame (or resuming the app) cannot confirm a single sighting.
                card.elapsed += Mathf.Clamp(deltaTime, 0f, .1f);
                if (card.elapsed < ConfirmationSeconds) continue;
                card.accepted = true;
                Debug.Log($"[CardScan] confirmed {card.name} at {card.center:F3}");
                Found?.Invoke(card.name, card.content);
            }
        }

        static bool SameLocation(Vector3 a, Vector3 b)
        {
            if ((a - b).sqrMagnitude < CenterTolerance * CenterTolerance) return true;
            // Two matches on one print can estimate different depths. Project both
            // rays onto the farther plane so the smaller apparent card sets the limit.
            float depth = Mathf.Max(a.z, b.z);
            Vector3 offset = (a / a.z - b / b.z) * depth;
            return offset.sqrMagnitude < CenterTolerance * CenterTolerance;
        }

        void Reset(Candidate card)
        {
            card.elapsed = 0;
            if (!card.accepted) return;
            card.accepted = false;
            Lost?.Invoke(card.name, card.content);
        }
    }
}

using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

class OwnershipTest
{
    sealed class Actor
    {
        public readonly Pawn Pawn;
        public readonly FaceLive47.State Face = new();
        public Actor(int id)
        {
            Pawn = new Pawn {thingIDNumber = id};
            Draw();
        }
        public void Draw(bool hidden = false) => RatkinEmotes.Draw(Pawn, Face, Pawn.DrawPos, hidden);
        public void Start()
        {
            Face.Cue = 1;
            Draw();
        }
        public bool Owns => EmoteBudget.Owns(Pawn.thingIDNumber);
    }

    static int failures;
    static void Check(string name, Func<Actor,Actor,bool> scenario)
    {
        Time.frameCount = 40;
        Find.TickManager.TicksGame = 1000;
        PlaybackMod.Preferences = new();
        EmoteBudget.Reset();
        var first = new Actor(1);
        var second = new Actor(2);
        first.Start();
        bool pass = first.Owns && !second.Owns && scenario(first, second);
        Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}");
        if (!pass) failures++;
    }

    static bool Transfer(Actor departing, Actor next)
    {
        bool released = !departing.Owns && !departing.Face.emote.playing;
        next.Start();
        Time.frameCount++;
        next.Draw();
        return released && next.Face.emote.playing && next.Owns && !departing.Owns;
    }

    static int Main()
    {
        Check("hidden head releases the slot before a same-frame peer", (a,b) => {
            a.Draw(hidden: true);
            return Transfer(a,b);
        });
        Check("departing map releases the slot before a paused peer", (a,b) => {
            a.Pawn.Map = new Map();
            Time.frameCount++;
            a.Draw();
            return Transfer(a,b);
        });
        Check("last simulation phase releases the slot on expiry", (a,b) => {
            var t = a.Face.emote;
            var micros = (long)ReactionTable.Ends[t.row][^1] * t.loops;
            Find.TickManager.TicksGame += (int)((micros * 60 + 999999) / 1000000);
            Time.frameCount++;
            a.Draw();
            return Transfer(a,b);
        });
        Check("disabled category yields to an enabled social episode", (a,b) => {
            PlaybackMod.Preferences.NonSocialFaces = false;
            a.Draw();
            b.Face.emote.pendingSocial = 1;
            b.Draw();
            return !a.Owns && b.Owns && b.Face.emote.socialPlaying;
        });
        Check("live paused episode keeps its slot across repaint", (a,b) => {
            Time.frameCount++;
            a.Draw();
            b.Start();
            return a.Owns && !b.Owns && a.Face.emote.playing;
        });
        Check("retiring one episode preserves the other reservation", (a,b) => {
            PlaybackMod.Preferences.MaxEmotes = 2;
            b.Start();
            bool both = a.Owns && b.Owns;
            a.Draw(hidden: true);
            a.Draw(hidden: true);
            return both && !a.Owns && b.Owns;
        });
        return failures == 0 ? 0 : 1;
    }
}

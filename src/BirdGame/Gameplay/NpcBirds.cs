using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    /// <summary>World data the NPC AI needs (implemented by ValleyNpcWorld on top of any GameWorld).</summary>
    public interface INpcWorld
    {
        float GroundHeight(float x, float z);
        Region RegionAt(float x, float z);
        bool IsWater(float x, float z);
        /// <summary>Lava: birds never land, walk, forage or spawn there.</summary>
        bool IsHazard(float x, float z);
        IList<Perch> Perches { get; }
        IList<Nest> Nests { get; }
        IList<Lake> Lakes { get; }
        float HalfSizeX { get; }
        float HalfSizeZ { get; }
    }

    public sealed class ValleyNpcWorld : INpcWorld
    {
        readonly GameWorld _v;
        public ValleyNpcWorld(GameWorld v) { _v = v; }
        public float GroundHeight(float x, float z) { float g = _v.GetGroundHeight(x, z), y; return _v.GetHazard(x, z, out y) ? Math.Max(g, y + 2f) : g; } // over lava: fly above the glow
        public Region RegionAt(float x, float z) { return _v.GetRegion(x, z); }
        public bool IsWater(float x, float z) { float h; bool f; return _v.GetWater(x, z, out h, out f) && !f; }
        public bool IsHazard(float x, float z) { float y; return _v.GetHazard(x, z, out y); }
        public IList<Perch> Perches { get { return _v.Perches; } }
        public IList<Nest> Nests { get { return _v.Nests; } }
        public IList<Lake> Lakes { get { return _v.Lakes; } }
        public float HalfSizeX { get { return _v.HalfSizeX; } }
        public float HalfSizeZ { get { return _v.HalfSizeZ; } }
    }

    public enum NpcState { Perched, Flying, Foraging, Resting, NestVisit, Alert, Flee, Curious, Attack, KnockedOut }

    /// <summary>How an NPC species reacts to players in combat terms.</summary>
    public enum NpcAggression
    {
        /// <summary>Never attacks; flees when hit.</summary>
        Passive,
        /// <summary>Predator: attacks players that come close (hawk).</summary>
        Hostile,
        /// <summary>Attacks when at least 3 of its group are near the player, or when one of them is hit (crow).</summary>
        GroupHostile,
        /// <summary>Attacks players that come too close to its home spot / nest (goose).</summary>
        Territorial,
        /// <summary>Fights back when hit, and defends nearby birds of its species (magpie, owl).</summary>
        Defensive,
    }

    public sealed class NpcSpeciesDef
    {
        public string Id;
        public int Count;
        public Region[] Regions;
        public float FlySpeed = 11f, WalkSpeed = 1.2f;
        /// <summary>Chance to flee (vs. just become alert) when the player gets close.</summary>
        public float Skittish = 0.6f;
        /// <summary>Chance to approach a slow, quiet player instead of fleeing.</summary>
        public float Curiosity = 0.1f;
        public float NoticeRadius = 16f;
        public string Call;
        public float CallMin = 8f, CallMax = 20f;
        public float CallVolume = 0.8f;
        public bool Nocturnal;
        public bool PrefersHigh;
        /// <summary>0..1: share of the birds that live within ~20 m of open water.</summary>
        public float Shore;
        /// <summary>0..1 weight: how much time is spent foraging on the ground.</summary>
        public float GroundTime = 0.4f;
        public int GroupSize = 1;
        /// <summary>Alarm-calls others when fleeing (blue jay).</summary>
        public bool Alarmist;
        public bool Drums;
        // ---- combat ----
        public float MaxHp = 25f;
        public NpcAggression Aggression = NpcAggression.Passive;
        public float AttackDamage = 5f;
        public float AttackCooldown = 1.6f;
        /// <summary>Distance at which it decides to attack (Hostile/GroupHostile: from the bird, Territorial: from its home spot).</summary>
        public float AggroRadius = 0f;
        public float Defense = 0f;
        public float Radius = 0.25f;
        public string AngrySound = "birds/angry";

        public string NameKey { get { return "npc." + Id; } }
        public bool IsAggressive { get { return Aggression == NpcAggression.Hostile || Aggression == NpcAggression.GroupHostile || Aggression == NpcAggression.Territorial; } }

        /// <summary>Regions by name, so map regions added later (SnowyForest...) are used when they exist.</summary>
        static Region[] R(params string[] names)
        {
            var l = new List<Region>();
            foreach (var n in names) { Region r; if (Enum.TryParse(n, out r) && !l.Contains(r)) l.Add(r); }
            return l.ToArray();
        }

        public static readonly NpcSpeciesDef[] All =
        {
            new NpcSpeciesDef { Id = "blue_jay", Count = 6, Regions = R("Forest", "DeepForest", "Autumn"), FlySpeed = 12f, WalkSpeed = 1.3f, Skittish = 0.55f, Curiosity = 0.15f, NoticeRadius = 18f, Call = "birds/blue_jay", CallMin = 6f, CallMax = 14f, CallVolume = 1f, GroundTime = 0.35f, Alarmist = true, MaxHp = 25f },
            new NpcSpeciesDef { Id = "woodpecker", Count = 4, Regions = R("Forest", "DeepForest", "SnowyForest", "Autumn", "Volcanic"), FlySpeed = 10f, Skittish = 0.5f, NoticeRadius = 14f, Call = "birds/woodpecker", CallMin = 15f, CallMax = 30f, GroundTime = 0.05f, PrefersHigh = true, Drums = true, MaxHp = 25f },
            new NpcSpeciesDef { Id = "owl", Count = 3, Regions = R("Forest", "Winter", "DeepForest", "SnowyForest", "Autumn"), FlySpeed = 10f, Skittish = 0.35f, NoticeRadius = 12f, Call = "birds/owl", CallMin = 10f, CallMax = 25f, GroundTime = 0.15f, PrefersHigh = true, Nocturnal = true, MaxHp = 45f, Aggression = NpcAggression.Defensive, AttackDamage = 7f, Radius = 0.3f },
            new NpcSpeciesDef { Id = "robin", Count = 7, Regions = R("Forest", "Plains", "DeepForest", "Autumn", "Lavender", "Volcanic"), FlySpeed = 11f, WalkSpeed = 1.1f, Skittish = 0.7f, Curiosity = 0.1f, NoticeRadius = 12f, Call = "birds/robin", CallMin = 8f, CallMax = 20f, GroundTime = 0.7f, MaxHp = 18f, Radius = 0.18f },
            new NpcSpeciesDef { Id = "wild_goose", Count = 5, Regions = R("Plains", "SnowyPlains", "Coast", "Autumn"), Shore = 0.6f, FlySpeed = 13f, WalkSpeed = 1.0f, Skittish = 0.45f, NoticeRadius = 20f, Call = "birds/wild_goose", CallMin = 8f, CallMax = 18f, CallVolume = 1f, GroundTime = 0.9f, GroupSize = 4, MaxHp = 50f, Aggression = NpcAggression.Territorial, AttackDamage = 6f, AttackCooldown = 1.4f, AggroRadius = 9f, Defense = 0.1f, Radius = 0.4f },
            new NpcSpeciesDef { Id = "magpie", Count = 6, Regions = R("Forest", "Winter", "Plains", "DeepForest", "SnowyForest", "Canyon", "Coast", "Volcanic", "Lavender", "Tropics", "Autumn", "Savanna"), FlySpeed = 12f, WalkSpeed = 1.4f, Skittish = 0.3f, Curiosity = 0.6f, NoticeRadius = 22f, Call = "birds/magpie", CallMin = 10f, CallMax = 22f, GroundTime = 0.5f, MaxHp = 35f, Aggression = NpcAggression.Defensive, AttackDamage = 6f, Radius = 0.28f },
            // ---- 0.2 Beta ----
            new NpcSpeciesDef { Id = "hawk", Count = 4, Regions = R("Forest", "Plains", "DeepForest", "SnowyPlains", "Canyon", "Volcanic", "Lavender", "Autumn", "Savanna"), FlySpeed = 15f, WalkSpeed = 1.2f, Skittish = 0.1f, NoticeRadius = 30f, Call = "birds/hawk", CallMin = 12f, CallMax = 26f, CallVolume = 1f, GroundTime = 0.1f, PrefersHigh = true, MaxHp = 65f, Aggression = NpcAggression.Hostile, AttackDamage = 9f, AttackCooldown = 2.2f, AggroRadius = 28f, Defense = 0.15f, Radius = 0.42f, AngrySound = "birds/hawk_screech" },
            new NpcSpeciesDef { Id = "crow", Count = 9, Regions = R("Forest", "Plains", "Winter", "DeepForest", "SnowyForest", "Canyon", "Coast", "Volcanic", "Savanna"), FlySpeed = 12.5f, WalkSpeed = 1.4f, Skittish = 0.3f, Curiosity = 0.4f, NoticeRadius = 20f, Call = "birds/crow", CallMin = 7f, CallMax = 16f, CallVolume = 0.9f, GroundTime = 0.55f, GroupSize = 5, MaxHp = 30f, Aggression = NpcAggression.GroupHostile, AttackDamage = 4.5f, AttackCooldown = 1.8f, AggroRadius = 20f, Radius = 0.3f },
            new NpcSpeciesDef { Id = "snow_bunting", Count = 9, Regions = R("Winter", "SnowyForest", "SnowyPlains"), FlySpeed = 11f, WalkSpeed = 1.2f, Skittish = 0.65f, Curiosity = 0.15f, NoticeRadius = 13f, Call = "birds/snow_bunting", CallMin = 6f, CallMax = 15f, GroundTime = 0.75f, GroupSize = 4, MaxHp = 15f, Radius = 0.16f },
            // ---- 0.4: realistic species (calls reuse the closest existing recording set) ----
            new NpcSpeciesDef { Id = "golden_eagle", Count = 2, Regions = R("Plains", "Winter", "SnowyPlains", "Canyon", "Coast", "Volcanic", "Savanna"), FlySpeed = 17f, WalkSpeed = 1.2f, Skittish = 0.1f, NoticeRadius = 32f, Call = "birds/eagle", CallMin = 16f, CallMax = 34f, CallVolume = 1f, GroundTime = 0.1f, PrefersHigh = true, MaxHp = 95f, Aggression = NpcAggression.Territorial, AttackDamage = 11f, AttackCooldown = 2.3f, AggroRadius = 14f, Defense = 0.2f, Radius = 0.5f, AngrySound = "birds/hawk_screech" },
            new NpcSpeciesDef { Id = "great_horned_owl", Count = 2, Regions = R("Forest", "DeepForest", "SnowyForest", "Canyon", "Volcanic"), FlySpeed = 11f, Skittish = 0.2f, NoticeRadius = 14f, Call = "birds/owl", CallMin = 12f, CallMax = 28f, GroundTime = 0.1f, PrefersHigh = true, Nocturnal = true, MaxHp = 60f, Aggression = NpcAggression.Defensive, AttackDamage = 9f, Radius = 0.38f },
            new NpcSpeciesDef { Id = "barn_owl", Count = 2, Regions = R("Plains", "Forest", "Canyon", "Lavender", "Savanna"), FlySpeed = 9f, Skittish = 0.45f, NoticeRadius = 14f, Call = "birds/hawk_screech", CallMin = 20f, CallMax = 45f, CallVolume = 0.35f, GroundTime = 0.15f, PrefersHigh = true, Nocturnal = true, MaxHp = 35f, Radius = 0.28f },
            new NpcSpeciesDef { Id = "jay", Count = 4, Regions = R("Forest", "DeepForest", "Autumn", "Lavender"), FlySpeed = 11f, WalkSpeed = 1.3f, Skittish = 0.6f, Curiosity = 0.1f, NoticeRadius = 20f, Call = "birds/blue_jay", CallMin = 10f, CallMax = 22f, GroundTime = 0.35f, Alarmist = true, MaxHp = 28f, Radius = 0.24f },
            new NpcSpeciesDef { Id = "blackbird", Count = 4, Regions = R("Forest", "Plains", "DeepForest", "Autumn", "Lavender", "Tropics", "Volcanic"), FlySpeed = 11f, WalkSpeed = 1.3f, Skittish = 0.65f, NoticeRadius = 14f, Call = "birds/robin", CallMin = 10f, CallMax = 24f, GroundTime = 0.75f, MaxHp = 22f, Radius = 0.2f },
            new NpcSpeciesDef { Id = "cardinal", Count = 4, Regions = R("Forest", "SnowyForest", "Winter", "Canyon", "Tropics", "Autumn"), FlySpeed = 10.5f, WalkSpeed = 1.1f, Skittish = 0.55f, Curiosity = 0.15f, NoticeRadius = 13f, Call = "birds/robin", CallMin = 9f, CallMax = 22f, GroundTime = 0.5f, GroupSize = 2, MaxHp = 20f, Radius = 0.18f },
            new NpcSpeciesDef { Id = "goldfinch", Count = 5, Regions = R("Plains", "Forest", "Canyon", "Coast", "Lavender", "Tropics", "Savanna"), FlySpeed = 11f, WalkSpeed = 1.0f, Skittish = 0.7f, NoticeRadius = 13f, Call = "birds/snow_bunting", CallMin = 7f, CallMax = 16f, GroundTime = 0.6f, GroupSize = 4, MaxHp = 14f, Radius = 0.15f },
            new NpcSpeciesDef { Id = "blue_tit", Count = 5, Regions = R("Forest", "DeepForest", "SnowyForest", "Autumn", "Lavender", "Volcanic"), FlySpeed = 10f, WalkSpeed = 0.9f, Skittish = 0.5f, Curiosity = 0.35f, NoticeRadius = 11f, Call = "birds/snow_bunting", CallMin = 6f, CallMax = 14f, GroundTime = 0.25f, PrefersHigh = true, GroupSize = 3, MaxHp = 12f, Radius = 0.14f },
            new NpcSpeciesDef { Id = "kingfisher", Count = 2, Regions = R("Forest", "Plains", "Coast", "Tropics", "Autumn"), Shore = 0.9f, FlySpeed = 14f, Skittish = 0.75f, NoticeRadius = 18f, Call = "birds/snow_bunting", CallMin = 12f, CallMax = 28f, GroundTime = 0.05f, PrefersHigh = true, MaxHp = 16f, Radius = 0.16f },
            new NpcSpeciesDef { Id = "grey_heron", Count = 2, Regions = R("Plains", "Forest", "Coast", "Tropics", "Autumn", "Savanna"), Shore = 0.85f, FlySpeed = 10f, WalkSpeed = 0.8f, Skittish = 0.5f, NoticeRadius = 24f, Call = "birds/raven", CallMin = 14f, CallMax = 32f, CallVolume = 0.7f, GroundTime = 0.85f, GroupSize = 1, MaxHp = 50f, Radius = 0.42f, Aggression = NpcAggression.Defensive, AttackDamage = 8f },
            new NpcSpeciesDef { Id = "mute_swan", Count = 2, Regions = R("Plains", "SnowyPlains", "Coast", "Autumn"), Shore = 0.9f, FlySpeed = 14f, WalkSpeed = 0.7f, Skittish = 0.15f, NoticeRadius = 18f, Call = "birds/wild_goose", CallMin = 14f, CallMax = 32f, CallVolume = 0.7f, GroundTime = 0.95f, GroupSize = 2, MaxHp = 90f, Radius = 0.55f, Aggression = NpcAggression.Territorial, AttackDamage = 9f, AttackCooldown = 1.7f, AggroRadius = 8f, Defense = 0.15f },
            new NpcSpeciesDef { Id = "puffin", Count = 4, Regions = R("Winter", "SnowyPlains", "Coast"), Shore = 0.9f, FlySpeed = 15f, WalkSpeed = 0.8f, Skittish = 0.35f, NoticeRadius = 13f, Call = "birds/penguin", CallMin = 14f, CallMax = 32f, CallVolume = 0.35f, GroundTime = 0.8f, GroupSize = 4, MaxHp = 24f, Radius = 0.2f, Curiosity = 0.3f },
            new NpcSpeciesDef { Id = "peafowl", Count = 2, Regions = R("Plains", "Forest", "DeepForest", "Lavender", "Tropics", "Savanna"), FlySpeed = 8f, WalkSpeed = 1.2f, Skittish = 0.3f, NoticeRadius = 18f, Call = "birds/parrot", CallMin = 14f, CallMax = 32f, CallVolume = 0.8f, GroundTime = 0.95f, GroupSize = 2, MaxHp = 60f, Radius = 0.42f, Aggression = NpcAggression.Defensive, AttackDamage = 7f },
            new NpcSpeciesDef { Id = "mallard", Count = 4, Regions = R("Plains", "Forest", "Coast", "Lavender", "Tropics", "Autumn", "Savanna"), Shore = 0.85f, FlySpeed = 15f, WalkSpeed = 0.7f, Skittish = 0.55f, NoticeRadius = 16f, Call = "birds/wild_goose", CallMin = 14f, CallMax = 32f, CallVolume = 0.45f, GroundTime = 0.9f, GroupSize = 2, MaxHp = 32f, Radius = 0.28f },
            new NpcSpeciesDef { Id = "cormorant", Count = 2, Regions = R("Plains", "Winter", "Coast", "Tropics"), Shore = 0.95f, FlySpeed = 13f, WalkSpeed = 0.6f, Skittish = 0.5f, NoticeRadius = 18f, Call = "birds/raven", CallMin = 14f, CallMax = 32f, CallVolume = 0.5f, GroundTime = 0.6f, GroupSize = 1, MaxHp = 42f, Radius = 0.36f },
            new NpcSpeciesDef { Id = "pheasant", Count = 3, Regions = R("Plains", "Forest", "Canyon", "Lavender", "Autumn", "Savanna"), FlySpeed = 12f, WalkSpeed = 1.6f, Skittish = 0.75f, NoticeRadius = 16f, Call = "birds/raven", CallMin = 14f, CallMax = 32f, CallVolume = 0.5f, GroundTime = 0.98f, GroupSize = 1, MaxHp = 36f, Radius = 0.3f },
        };

        public static NpcSpeciesDef Get(string id) { foreach (var d in All) if (d.Id == id) return d; return All[0]; }
    }

    public sealed class NpcBird
    {
        public int Index;
        public NpcSpeciesDef Def;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Yaw;
        public NpcState State;
        public float StateTime, StateDuration;
        /// <summary>Activity to start when the current flight arrives.</summary>
        public NpcState ArriveState;
        public Vector3 Target;
        public float TargetYaw;
        public Vector3 Anchor;      // foraging centre / group anchor
        public int Group = -1;
        public float Alert;
        public bool Pecking, Flapping, Hopping;
        public float Bank, Pitch, HeadYaw;
        public float CallTimer, DrumTimer, ReactCooldown, AnswerDelay = -1f;
        public float LodAccum;
        public float CruiseAltitude;
        public float SubTimer;
        public NpcState ResumeState;
        public bool Airborne { get { return State == NpcState.Flying || State == NpcState.Flee || State == NpcState.Attack || (State == NpcState.Curious && Flapping); } }
        // ---- combat ----
        public float Hp, MaxHp;
        public float StunTime, AttackTimer, HitFlash, Wary;
        /// <summary>Player id this bird is attacking (-1 = none).</summary>
        public int TargetId = -1;
        public int LastAttackerId = -1;
        /// <summary>Seconds since this bird last struck (animation).</summary>
        public float SinceStrike = 99f;
        public bool KnockedOut { get { return State == NpcState.KnockedOut; } }
        public bool Hostile { get { return State == NpcState.Attack; } }
    }

    /// <summary>Per-frame information about the player for the NPC AI.</summary>
    public struct NpcContext
    {
        public Vector3 PlayerPos;
        public float PlayerSpeed;
        /// <summary>1 = normal, lower = harder to notice (Raven Shadow Flight).</summary>
        public float PlayerVisibility;
        /// <summary>Parrot Mimicry passive.</summary>
        public bool Mimicry;
        /// <summary>0 = day, 1 = night.</summary>
        public float Night;
        public bool PlayerCalled;
        public bool EchoCall;
        public float EchoRadius;
        /// <summary>Microphone loudness 0..1 (0 when voice input is off).</summary>
        public float MicLevel;
        /// <summary>All players the NPCs can see / attack. Null = only the local player (id 0) at PlayerPos.</summary>
        public IList<NpcTarget> Targets;
    }

    public struct NpcTarget
    {
        public int Id;
        public Vector3 Position;
        public float Radius;
        /// <summary>1 = normal, lower = harder to notice (Shadow Flight, Silent Swoop).</summary>
        public float Visibility;
        public bool Alive;
        public bool Invulnerable;
        public float Defense;
    }

    public struct NpcSound
    {
        public string Id;
        public Vector3 Position;
        public float Volume, Pitch;
    }

    /// <summary>
    /// The wild birds of Forest Valley: spawning by species/region, a state machine per bird
    /// (Perched, Flying, Foraging, Resting, NestVisit, Alert, Flee, Curious) and reactions to the player,
    /// player calls, Echo Call and microphone loudness. Far birds update at a lower rate. Pure logic (no GL).
    /// </summary>
    public sealed class NpcManager
    {
        public readonly List<NpcBird> Birds = new List<NpcBird>();
        public readonly List<NpcSound> Sounds = new List<NpcSound>();
        /// <summary>Number of birds that answered a player call / voice this frame.</summary>
        public int AnswersThisFrame { get; private set; }
        public int FleeingCount { get; private set; }

        /// <summary>Birds farther than this update at LodInterval.</summary>
        public float LodDistance = 110f;
        public float LodInterval = 0.25f;
        /// <summary>Birds farther than this do not emit sounds.</summary>
        public float SoundDistance = 90f;
        /// <summary>0.2 Beta: about 1.45x more NPCs than 0.1 (far ones are drawn with LODs).</summary>
        public const float BaseDensity = 1.45f;
        /// <summary>Attacks made by NPCs this frame (apply to the target players).</summary>
        public readonly List<HitResult> NpcHits = new List<HitResult>();
        /// <summary>Number of NPCs currently attacking someone.</summary>
        public int AttackingCount { get; private set; }
        public int KnockoutsTotal { get; private set; }
        readonly List<NpcTarget> _single = new List<NpcTarget>(1);

        readonly INpcWorld _world;
        readonly Rng _rng;
        float _micCooldown;
        NpcContext _ctx;

        readonly IDictionary<string, int> _species;

        /// <param name="species">Species of the map and their number (MapRules.Birds); null = all species with their default count.</param>
        public NpcManager(INpcWorld world, int seed, float density = 1f, IDictionary<string, int> species = null)
        {
            _world = world;
            _rng = new Rng(seed);
            _species = species;
            Spawn(density);
        }

        // ======================= Spawning =======================
        void Spawn(float density)
        {
            int group = 0;
            foreach (var def in NpcSpeciesDef.All)
            {
                if (def.Regions.Length == 0) continue;
                int n = def.Count;
                if (_species != null && !_species.TryGetValue(def.Id, out n)) continue;
                int count = Math.Max(def.GroupSize, (int)Math.Round(n * density * BaseDensity));
                for (int i = 0; i < count; i += def.GroupSize)
                {
                    Vector3 anchor = PickSpot(def);
                    int gsize = Math.Min(def.GroupSize, count - i);
                    for (int g = 0; g < gsize; g++)
                    {
                        var b = new NpcBird { Index = Birds.Count, Def = def, Anchor = anchor, Group = def.GroupSize > 1 ? group : -1, Hp = def.MaxHp, MaxHp = def.MaxHp };
                        b.Yaw = _rng.Range(-MathX.Pi, MathX.Pi);
                        b.CallTimer = _rng.Range(2f, def.CallMax);
                        b.DrumTimer = _rng.Range(3f, 9f);
                        Vector3 p = anchor + new Vector3(_rng.Range(-4f, 4f), 0, _rng.Range(-4f, 4f));
                        p.Y = _world.GroundHeight(p.X, p.Z);
                        b.Position = p;
                        Birds.Add(b);
                        // start: perched for tree birds, foraging for ground birds
                        int perch = def.GroundTime < 0.5f ? FindPerch(b, b.Position, 80f) : -1;
                        if (perch >= 0) { b.Position = _world.Perches[perch].Position; b.Yaw = _world.Perches[perch].Yaw; SetState(b, NpcState.Perched, _rng.Range(5f, 25f)); }
                        else SetState(b, NpcState.Foraging, _rng.Range(10f, 30f));
                    }
                    if (def.GroupSize > 1) group++;
                }
            }
        }

        Vector3 PickSpot(NpcSpeciesDef def)
        {
            bool shore = def.Shore > 0f && _rng.Chance(def.Shore);
            // the place that meets the most wishes; the last resort is any dry spot
            Vector3 best = Vector3.Zero; int bestScore = -1;
            for (int tries = 0; tries < (shore ? 240 : 80); tries++)
            {
                var p = new Vector3(_rng.Range(-_world.HalfSizeX * 0.9f, _world.HalfSizeX * 0.9f), 0, _rng.Range(-_world.HalfSizeZ * 0.9f, _world.HalfSizeZ * 0.9f));
                if (Blocked(p.X, p.Z)) continue;
                bool home = Array.IndexOf(def.Regions, _world.RegionAt(p.X, p.Z)) >= 0;
                int score = (home ? 2 : 0) + (shore && home && NearWater(p) ? 1 : 0);
                if (score > bestScore) { bestScore = score; best = p; }
                if (score == (shore ? 3 : 2)) break;
            }
            return Ground(best);
        }

        /// <summary>Not a place to stand: open water, or lava within two metres.</summary>
        bool Blocked(float x, float z)
        {
            return _world.IsWater(x, z) || _world.IsHazard(x, z) || _world.IsHazard(x + 2f, z) || _world.IsHazard(x - 2f, z) || _world.IsHazard(x, z + 2f) || _world.IsHazard(x, z - 2f);
        }

        bool NearWater(Vector3 p)
        {
            for (int ring = 1; ring <= 2; ring++)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * MathX.TwoPi / 8f, r = ring * 10f;
                    if (_world.IsWater(p.X + (float)Math.Cos(a) * r, p.Z + (float)Math.Sin(a) * r)) return true;
                }
            return false;
        }

        Vector3 Ground(Vector3 p) { p.Y = _world.GroundHeight(p.X, p.Z); return p; }

        int FindPerch(NpcBird b, Vector3 near, float maxDist, Vector3? avoid = null)
        {
            var perches = _world.Perches;
            if (perches.Count == 0) return -1;
            int best = -1; float bestScore = float.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                int i = _rng.Range(0, perches.Count);
                var pp = perches[i];
                float d = Vector2.Distance(new Vector2(pp.Position.X, pp.Position.Z), new Vector2(near.X, near.Z));
                if (d > maxDist || _world.IsHazard(pp.Position.X, pp.Position.Z)) continue;
                if (Array.IndexOf(b.Def.Regions, _world.RegionAt(pp.Position.X, pp.Position.Z)) < 0 && b.Def.Id != "magpie") continue;
                float score = d + (b.Def.PrefersHigh && !pp.High ? 30f : 0f) + _rng.Range(0f, 15f);
                if (avoid.HasValue && Vector3.Distance(pp.Position, avoid.Value) < 25f) score += 200f;
                if (score < bestScore) { bestScore = score; best = i; }
            }
            return best;
        }

        // ======================= Update =======================
        public void Update(float dt, NpcContext ctx)
        {
            _ctx = ctx;
            Sounds.Clear();
            NpcHits.Clear();
            AnswersThisFrame = 0;
            FleeingCount = 0;
            AttackingCount = 0;
            if (_ctx.Targets == null)
            {
                _single.Clear();
                _single.Add(new NpcTarget { Id = 0, Position = ctx.PlayerPos, Radius = 0.3f, Visibility = ctx.PlayerVisibility, Alive = true });
                _ctx.Targets = _single;
            }
            if (_micCooldown > 0) _micCooldown -= dt;

            bool micLoud = ctx.MicLevel >= 0.55f, micMid = ctx.MicLevel >= 0.2f;
            bool micEvent = (micLoud || micMid) && _micCooldown <= 0f;
            if (micEvent) _micCooldown = 0.6f;

            foreach (var b in Birds)
            {
                float dist = Vector3.Distance(b.Position, ctx.PlayerPos);
                // ----- global stimuli (always processed, even for far birds) -----
                bool busy = b.State == NpcState.KnockedOut || b.State == NpcState.Attack;
                if (!busy && ctx.EchoCall && dist < ctx.EchoRadius && b.State != NpcState.Curious) StartCurious(b, 8f);
                if (!busy && ctx.PlayerCalled && dist < 32f) ReactToCall(b, dist);
                if (!busy && micEvent && dist < (micLoud ? 40f : 22f)) ReactToVoice(b, micLoud);
                if (b.AnswerDelay >= 0f)
                {
                    b.AnswerDelay -= dt;
                    if (b.AnswerDelay < 0f) { EmitCall(b, ctx.PlayerPos, 1f); AnswersThisFrame++; }
                }

                // ----- LOD -----
                float step = dt;
                if (dist > LodDistance && b.State != NpcState.Attack && b.State != NpcState.KnockedOut)
                {
                    b.LodAccum += dt;
                    if (b.LodAccum < LodInterval) continue;
                    step = b.LodAccum;
                }
                b.LodAccum = 0;
                UpdateBird(b, step, dist);
                if (b.State == NpcState.Flee) FleeingCount++;
                if (b.State == NpcState.Attack) AttackingCount++;
            }
        }

        void ReactToCall(NpcBird b, float dist)
        {
            if (b.ReactCooldown > 0) return;
            b.ReactCooldown = 3f;
            float r = _rng.NextFloat();
            if (_ctx.Mimicry)
            {
                // Parrot: other birds take the mimicked call for one of their own
                if (r < 0.45f) StartCurious(b, 10f);
                else if (r < 0.9f) b.AnswerDelay = _rng.Range(0.4f, 1.4f);
            }
            else
            {
                if (r < 0.4f) b.AnswerDelay = _rng.Range(0.5f, 1.6f);
                else if (r < 0.65f) StartAlert(b);
                else if (r < 0.75f && b.Def.Curiosity > 0.3f) StartCurious(b, 6f);
            }
        }

        void ReactToVoice(NpcBird b, bool loud)
        {
            if (b.ReactCooldown > 0) return;
            b.ReactCooldown = 2.5f;
            float r = _rng.NextFloat();
            if (loud)
            {
                if (r < 0.35f) StartFlee(b);
                else if (r < 0.7f) StartAlert(b);
                else b.AnswerDelay = _rng.Range(0.3f, 1.2f);
            }
            else
            {
                if (r < 0.5f) StartAlert(b);
                else if (r < 0.8f) b.AnswerDelay = _rng.Range(0.4f, 1.5f);
            }
        }

        void UpdateBird(NpcBird b, float dt, float dist)
        {
            var def = b.Def;
            b.StateTime += dt;
            if (b.ReactCooldown > 0) b.ReactCooldown -= dt;
            bool night = _ctx.Night > 0.5f;
            bool active = def.Nocturnal ? night : !night;

            // ----- combat timers / aggression -----
            if (b.AttackTimer > 0) b.AttackTimer -= dt;
            if (b.HitFlash > 0) b.HitFlash -= dt;
            if (b.Wary > 0) b.Wary -= dt;
            b.SinceStrike += dt;
            if (b.State == NpcState.KnockedOut) { UpdateKnockedOut(b, dt); return; }
            if (b.StunTime > 0)
            {
                b.StunTime -= dt;
                b.Velocity = MathX.Damp(b.Velocity, Vector3.Zero, 3f, dt);
                b.Position += b.Velocity * dt;
                float gy = _world.GroundHeight(b.Position.X, b.Position.Z);
                if (b.Position.Y < gy) b.Position.Y = gy;
                return;
            }
            if (b.State == NpcState.Attack) { UpdateAttack(b, dt); return; }
            if (b.Def.IsAggressive && b.State != NpcState.Flee && b.Wary <= 0 && TryAggro(b)) return;

            // ----- noticing the player -----
            float visibility = _ctx.PlayerVisibility * (_ctx.Mimicry ? 0.6f : 1f);
            float notice = def.NoticeRadius * visibility * (1f + Math.Min(_ctx.PlayerSpeed, 20f) / 20f);
            if (dist < notice && b.ReactCooldown <= 0 && b.State != NpcState.Flee)
            {
                b.ReactCooldown = 1.5f;
                bool threatening = _ctx.PlayerSpeed > 7f || dist < notice * 0.45f;
                if (b.State == NpcState.Curious) { if (_ctx.PlayerSpeed > 9f && _rng.Chance(def.Skittish)) StartFlee(b); }
                else if (b.State == NpcState.Alert) { if (threatening && _rng.Chance(0.35f + def.Skittish * 0.6f)) StartFlee(b); }
                else if (!threatening && _ctx.PlayerSpeed < 4f && _rng.Chance(def.Curiosity * (_ctx.Mimicry ? 1.6f : 1f))) StartCurious(b, _rng.Range(6f, 12f));
                else if (threatening && _rng.Chance(def.Skittish * (_ctx.Mimicry ? 0.5f : 1f))) StartFlee(b);
                else StartAlert(b);
            }

            // ----- ambient calls -----
            if (b.State != NpcState.Flee)
            {
                b.CallTimer -= dt;
                if (b.CallTimer <= 0)
                {
                    b.CallTimer = _rng.Range(def.CallMin, def.CallMax) * (active ? 1f : 3f);
                    if (active || def.Nocturnal == night) EmitCall(b, b.Position, def.CallVolume);
                }
            }

            b.Pecking = false; b.Hopping = false;
            switch (b.State)
            {
                case NpcState.Perched: UpdatePerched(b, dt, active); break;
                case NpcState.Resting: if (b.StateTime > b.StateDuration) NextActivity(b, active); LookAround(b, dt); break;
                case NpcState.Foraging: UpdateForaging(b, dt, active); break;
                case NpcState.NestVisit: UpdateNestVisit(b, dt, active); break;
                case NpcState.Alert: UpdateAlert(b, dt, dist); break;
                case NpcState.Flying:
                case NpcState.Flee: UpdateFlight(b, dt); break;
                case NpcState.Curious: UpdateCurious(b, dt, dist); break;
            }
            b.Alert = MathX.Damp(b.Alert, b.State == NpcState.Alert || b.State == NpcState.Curious ? 1f : 0f, 4f, dt);
        }

        // ======================= Combat =======================
        bool TryAggro(NpcBird b)
        {
            var def = b.Def;
            if (b.Hp < b.MaxHp * 0.35f) return false;
            if (def.Aggression == NpcAggression.Hostile && _ctx.Night > 0.6f) return false; // hawks hunt by day
            int best = -1; float bestD = float.MaxValue;
            for (int i = 0; i < _ctx.Targets.Count; i++)
            {
                var t = _ctx.Targets[i];
                if (!t.Alive) continue;
                Vector3 from = def.Aggression == NpcAggression.Territorial ? b.Anchor : b.Position;
                float d = Vector3.Distance(from, t.Position);
                if (d > def.AggroRadius * MathX.Clamp(t.Visibility, 0.1f, 1f)) continue;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return false;
            var target = _ctx.Targets[best];
            if (def.Aggression == NpcAggression.GroupHostile)
            {
                if (b.Group < 0) return false;
                int near = 0;
                foreach (var o in Birds)
                    if (o.Group == b.Group && !o.KnockedOut && Vector3.DistanceSquared(o.Position, target.Position) < 25f * 25f) near++;
                if (near < 3) return false;
            }
            if (b.ReactCooldown > 0 && def.Aggression == NpcAggression.Hostile) return false;
            b.ReactCooldown = 1f;
            if (def.Aggression == NpcAggression.Hostile && !_rng.Chance(0.35f)) return false;
            StartAttack(b, target.Id);
            return true;
        }

        /// <summary>Makes a bird attack a player (also used for retaliation and multiplayer).</summary>
        public void StartAttack(NpcBird b, int targetId)
        {
            if (b.KnockedOut || b.State == NpcState.Attack && b.TargetId == targetId) return;
            b.TargetId = targetId;
            SetState(b, NpcState.Attack, _rng.Range(18f, 28f));
            b.Flapping = true;
            b.SubTimer = 0;
            b.AttackTimer = Math.Max(b.AttackTimer, 0.6f);
            Emit(b.Def.AngrySound ?? "birds/angry", b.Position, 1f, _rng.Range(0.95f, 1.08f));
            if (b.Group >= 0)
                foreach (var o in Birds)
                    if (o != b && o.Group == b.Group && !o.KnockedOut && o.State != NpcState.Attack && o.Hp > o.MaxHp * 0.35f)
                    {
                        o.TargetId = targetId; SetState(o, NpcState.Attack, _rng.Range(15f, 25f)); o.Flapping = true;
                        o.AttackTimer = _rng.Range(0.8f, 2f);
                    }
        }

        bool FindTarget(int id, out NpcTarget t)
        {
            for (int i = 0; i < _ctx.Targets.Count; i++) if (_ctx.Targets[i].Id == id) { t = _ctx.Targets[i]; return t.Alive; }
            t = default(NpcTarget);
            return false;
        }

        void UpdateAttack(NpcBird b, float dt)
        {
            var def = b.Def;
            NpcTarget t;
            bool giveUp = !FindTarget(b.TargetId, out t) || b.StateTime > b.StateDuration || b.Hp < b.MaxHp * 0.3f;
            if (!giveUp)
            {
                float leash = def.Aggression == NpcAggression.Territorial ? Vector3.Distance(t.Position, b.Anchor) : Vector3.Distance(t.Position, b.Position);
                if (leash > (def.Aggression == NpcAggression.Territorial ? def.AggroRadius * 2.2f : Math.Max(def.AggroRadius, 18f) * 2.5f)) giveUp = true;
            }
            if (giveUp)
            {
                b.TargetId = -1; b.Wary = 8f;
                if (def.Aggression == NpcAggression.Territorial) FlyTo(b, b.Anchor, NpcState.Foraging, 0);
                else StartFlee(b, true);
                return;
            }
            Vector3 aim = t.Position + Vector3.UnitY * (t.Radius * 0.8f);
            float reach = def.Radius + t.Radius + 0.9f;
            float d = Vector3.Distance(b.Position, aim);
            if (b.SubTimer > 0)
            {
                // after a strike: swoop past / pull up before the next pass (dogfight)
                b.SubTimer -= dt;
                Vector3 away = b.Position - t.Position; away.Y = 0;
                away = MathX.SafeNormalize(away, new Vector3((float)Math.Sin(b.Yaw), 0, (float)Math.Cos(b.Yaw)));
                Vector3 dest = b.Position + away * 6f + Vector3.UnitY * 2.5f;
                FlyTowards(b, dest, dt, def.FlySpeed * 1.1f, 3f);
                return;
            }
            FlyTowards(b, aim, dt, def.FlySpeed * (d < 6f ? 0.8f : 1.15f), d > 25f ? 6f : 0.5f);
            b.Flapping = true;
            if (d < reach && b.AttackTimer <= 0f && !t.Invulnerable)
            {
                b.AttackTimer = def.AttackCooldown * _rng.Range(0.85f, 1.2f);
                b.SinceStrike = 0;
                bool crit = _rng.Chance(0.08f);
                float dmg = def.AttackDamage * _rng.Range(0.85f, 1.15f) * (crit ? 1.6f : 1f) * (1f - MathX.Clamp(t.Defense, 0f, 0.6f));
                NpcHits.Add(new HitResult
                {
                    TargetId = t.Id, TargetIsPlayer = true, AttackerId = -1 - b.Index, Kind = AttackKind.NpcStrike,
                    Damage = Math.Max(1f, dmg), Crit = crit,
                    Knockback = CombatMath.KnockbackVector(b.Position, t.Position, def.Id == "hawk" ? 5f : 3f),
                    Stun = crit && def.Id == "hawk" ? 0.4f : 0f, Position = aim,
                });
                b.SubTimer = _rng.Range(0.6f, 1.1f);
            }
        }

        void UpdateKnockedOut(NpcBird b, float dt)
        {
            // lies dazed on the ground (no gore), then recovers and flies away
            b.Flapping = false; b.Pecking = false;
            b.Velocity = MathX.Damp(b.Velocity, Vector3.Zero, 2f, dt);
            float gy = _world.GroundHeight(b.Position.X, b.Position.Z);
            b.Position += new Vector3(b.Velocity.X, 0, b.Velocity.Z) * dt;
            b.Position.Y = Math.Max(gy, b.Position.Y - 6f * dt);
            b.Pitch = MathX.Damp(b.Pitch, 0f, 4f, dt);
            if (b.StateTime > b.StateDuration)
            {
                b.Hp = b.MaxHp * 0.6f;
                b.Wary = 90f;
                b.TargetId = -1;
                StartFlee(b, true);
            }
        }

        /// <summary>Applies a hit to an NPC. Returns true if it was knocked out by this hit.</summary>
        public bool ApplyHit(NpcBird b, HitResult h)
        {
            if (b.KnockedOut) return false;
            b.Hp -= h.Damage;
            b.HitFlash = 0.18f;
            b.LastAttackerId = h.AttackerId;
            b.Velocity += h.Knockback;
            if (b.Hp <= 0)
            {
                b.Hp = 0;
                KnockoutsTotal++;
                SetState(b, NpcState.KnockedOut, 5f);
                Emit("sfx/knockout", b.Position, 1f, 1f);
                return true;
            }
            if (h.Stun > 0) b.StunTime = Math.Max(b.StunTime, h.Stun);
            // reactions
            var def = b.Def;
            if (h.AttackerId >= 0 && def.Aggression != NpcAggression.Passive && b.Hp > b.MaxHp * 0.3f) StartAttack(b, h.AttackerId);
            else if (b.State != NpcState.Attack || b.Hp <= b.MaxHp * 0.3f) StartFleeFrom(b, h.Position - h.Knockback);
            if (h.AttackerId >= 0)
                foreach (var o in Birds)
                {
                    if (o == b || o.KnockedOut || Vector3.DistanceSquared(o.Position, b.Position) > 15f * 15f) continue;
                    if (o.Def == def && def.Aggression == NpcAggression.Defensive && o.Hp > o.MaxHp * 0.5f) StartAttack(o, h.AttackerId);
                    else if (o.Def.Aggression == NpcAggression.Passive && o.State != NpcState.Flee && _rng.Chance(0.5f)) StartFlee(o);
                }
            return false;
        }

        void StartFleeFrom(NpcBird b, Vector3 from)
        {
            var saved = _ctx.PlayerPos;
            _ctx.PlayerPos = from;
            if (b.State == NpcState.Flee) b.State = NpcState.Alert; // allow re-flee from the new threat
            StartFlee(b, true);
            _ctx.PlayerPos = saved;
        }

        /// <summary>NPC targets within radius of center (for resolving player attacks).</summary>
        public void GatherTargets(Vector3 center, float radius, List<CombatTarget> output)
        {
            float r2 = radius * radius;
            foreach (var b in Birds)
            {
                if (b.KnockedOut || Vector3.DistanceSquared(b.Position, center) > r2) continue;
                output.Add(new CombatTarget { Id = b.Index, IsPlayer = false, Position = b.Position + Vector3.UnitY * b.Def.Radius, Radius = b.Def.Radius + 0.1f, Defense = b.Def.Defense });
            }
        }

        void LookAround(NpcBird b, float dt)
        {
            b.SubTimer -= dt;
            if (b.SubTimer <= 0) { b.SubTimer = _rng.Range(1f, 3.5f); b.TargetYaw = _rng.Range(-1f, 1f); }
            b.HeadYaw = MathX.Damp(b.HeadYaw, b.TargetYaw, 5f, dt);
        }

        void UpdatePerched(NpcBird b, float dt, bool active)
        {
            LookAround(b, dt);
            b.Velocity = Vector3.Zero;
            if (b.Def.Drums && active)
            {
                b.DrumTimer -= dt;
                if (b.DrumTimer <= 0) { b.DrumTimer = _rng.Range(4f, 10f); Emit("birds/woodpecker_drum", b.Position, 0.9f, 1f); b.Pecking = true; }
                if (b.DrumTimer > 0 && b.DrumTimer < 0.6f) b.Pecking = true;
            }
            if (b.StateTime > b.StateDuration) NextActivity(b, active);
        }

        void UpdateForaging(NpcBird b, float dt, bool active)
        {
            // walk to a nearby spot, peck for a while, repeat
            Vector3 to = b.Target - b.Position; to.Y = 0;
            float d = to.Length();
            if (b.SubTimer > 0)
            {
                b.SubTimer -= dt;
                b.Pecking = true;
                b.Velocity = Vector3.Zero;
            }
            else if (d < 0.3f)
            {
                b.SubTimer = _rng.Range(0.8f, 2.5f);
                Vector3 off = new Vector3(_rng.Range(-6f, 6f), 0, _rng.Range(-6f, 6f));
                if (b.Group >= 0) off *= 0.6f;
                b.Target = Ground(b.Anchor + off);
                if (Blocked(b.Target.X, b.Target.Z)) b.Target = Ground(b.Anchor);
            }
            else
            {
                Vector3 dir = to / d;
                float sp = b.Def.WalkSpeed;
                b.Velocity = dir * sp;
                Vector3 step = b.Position + b.Velocity * dt;
                if (_world.IsHazard(step.X + dir.X, step.Z + dir.Z)) { b.Target = b.Position; b.Velocity = Vector3.Zero; return; } // the lava's edge: look for another spot
                b.Position = step;
                b.Position.Y = _world.GroundHeight(b.Position.X, b.Position.Z);
                b.Yaw = MathX.DampAngle(b.Yaw, (float)Math.Atan2(dir.X, dir.Z), 8f, dt);
                b.Hopping = b.Def.Id != "wild_goose";
            }
            if (b.StateTime > b.StateDuration) NextActivity(b, active);
        }

        void UpdateNestVisit(NpcBird b, float dt, bool active)
        {
            // hop around the nest rim
            b.SubTimer -= dt;
            if (b.SubTimer <= 0)
            {
                b.SubTimer = _rng.Range(0.7f, 1.8f);
                float a = _rng.Range(0f, MathX.TwoPi);
                b.Target = b.Anchor + new Vector3((float)Math.Cos(a) * 0.35f, 0.05f, (float)Math.Sin(a) * 0.35f);
                b.TargetYaw = _rng.Range(-MathX.Pi, MathX.Pi);
            }
            b.Position = MathX.Damp(b.Position, b.Target, 6f, dt);
            b.Yaw = MathX.DampAngle(b.Yaw, b.TargetYaw, 5f, dt);
            b.Hopping = Vector3.Distance(b.Position, b.Target) > 0.05f;
            b.Pecking = !b.Hopping && b.SubTimer < 0.5f;
            if (b.StateTime > b.StateDuration) NextActivity(b, active);
        }

        void UpdateAlert(NpcBird b, float dt, float dist)
        {
            Vector3 to = _ctx.PlayerPos - b.Position;
            b.Yaw = MathX.DampAngle(b.Yaw, (float)Math.Atan2(to.X, to.Z), 6f, dt);
            b.HeadYaw = MathX.Damp(b.HeadYaw, 0, 6f, dt);
            b.Velocity = Vector3.Zero;
            if (b.StateTime > b.StateDuration)
            {
                if (b.ResumeState == NpcState.Perched || b.ResumeState == NpcState.Foraging || b.ResumeState == NpcState.Resting)
                    SetState(b, b.ResumeState, _rng.Range(6f, 16f));
                else NextActivity(b, true);
            }
        }

        void UpdateCurious(NpcBird b, float dt, float dist)
        {
            Vector3 p = _ctx.PlayerPos;
            Vector3 to = p - b.Position;
            float hd = new Vector2(to.X, to.Z).Length();
            float want = 3f + (b.Index % 3);
            if (hd > 14f || (b.Flapping && hd > want + 0.5f))
            {
                // fly over to the player
                b.Flapping = true;
                Vector3 dest = p - Vector3.Normalize(new Vector3(to.X, 0, to.Z) + new Vector3(0.001f, 0, 0)) * want;
                dest.Y = _world.GroundHeight(dest.X, dest.Z);
                if (_world.IsHazard(dest.X, dest.Z)) dest.Y += 4f;
                FlyTowards(b, dest, dt, b.Def.FlySpeed * 0.9f, 4f);
                if (_world.IsHazard(b.Position.X, b.Position.Z)) { } // keep flying
                else if (Vector3.Distance(b.Position, dest) < 0.5f || (hd <= want + 0.5f && b.Position.Y - dest.Y < 0.4f)) { b.Flapping = false; b.Position.Y = dest.Y; }
            }
            else
            {
                b.Flapping = false;
                b.Position.Y = _world.GroundHeight(b.Position.X, b.Position.Z);
                if (hd > want + 0.6f)
                {
                    Vector3 dir = new Vector3(to.X, 0, to.Z) / hd;
                    b.Velocity = dir * b.Def.WalkSpeed * 1.4f;
                    if (_world.IsHazard(b.Position.X + dir.X * 1.5f, b.Position.Z + dir.Z * 1.5f)) b.Velocity = Vector3.Zero;
                    b.Position += b.Velocity * dt;
                    b.Hopping = true;
                }
                else { b.Velocity = Vector3.Zero; b.Pecking = _rng.Chance(dt * 0.6f); }
                b.Yaw = MathX.DampAngle(b.Yaw, (float)Math.Atan2(to.X, to.Z), 6f, dt);
            }
            if (b.StateTime > b.StateDuration) NextActivity(b, true);
        }

        void UpdateFlight(NpcBird b, float dt)
        {
            float speed = b.Def.FlySpeed * (b.State == NpcState.Flee ? 1.4f : 1f);
            bool arrived = FlyTowards(b, b.Target, dt, speed, b.CruiseAltitude);
            if (arrived || b.StateTime > 60f)
            {
                b.Position = b.Target;
                b.Flapping = false;
                if (b.State == NpcState.Flee) { NextActivity(b, true, true); return; }
                var next = b.ArriveState;
                b.Yaw = b.TargetYaw != 0 && next == NpcState.Perched ? b.TargetYaw : b.Yaw;
                if (next == NpcState.Foraging) { b.Anchor = b.Position; b.Target = b.Position; }
                SetState(b, next, next == NpcState.Perched ? _rng.Range(8f, 30f) : next == NpcState.NestVisit ? _rng.Range(8f, 15f) : next == NpcState.Resting ? _rng.Range(10f, 30f) : _rng.Range(15f, 40f));
            }
        }

        /// <summary>Moves a flying bird towards dest at cruise altitude above the terrain. Returns true on arrival.</summary>
        bool FlyTowards(NpcBird b, Vector3 dest, float dt, float speed, float cruise)
        {
            Vector3 to = dest - b.Position;
            float hd = new Vector2(to.X, to.Z).Length();
            if (hd < 0.4f && Math.Abs(to.Y) < 0.4f) return true;
            Vector3 hdir = hd > 1e-3f ? new Vector3(to.X, 0, to.Z) / hd : Vector3.Zero;
            // look ahead for terrain
            float ahead = Math.Min(hd, 25f);
            float groundAhead = Math.Max(_world.GroundHeight(b.Position.X, b.Position.Z), _world.GroundHeight(b.Position.X + hdir.X * ahead, b.Position.Z + hdir.Z * ahead));
            float cruiseY = Math.Max(groundAhead + cruise, dest.Y + 1f);
            float desiredY = hd < 6f + (b.Position.Y - dest.Y) * 1.2f ? dest.Y : cruiseY;
            float vy = MathX.Clamp((desiredY - b.Position.Y) * 1.5f, -speed * 0.6f, speed * 0.5f);
            float hs = Math.Min(speed, hd / Math.Max(dt, 1e-3f));
            if (hd < 4f) hs = Math.Min(hs, 2f + hd);
            Vector3 v = hdir * hs + Vector3.UnitY * vy;
            b.Velocity = MathX.Damp(b.Velocity, v, 4f, dt);
            b.Position += b.Velocity * dt;
            float minY = _world.GroundHeight(b.Position.X, b.Position.Z);
            if (b.Position.Y < minY) b.Position.Y = minY;
            if (hd > 0.3f)
            {
                float newYaw = (float)Math.Atan2(hdir.X, hdir.Z);
                float dy = MathX.WrapAngle(newYaw - b.Yaw);
                b.Yaw = MathX.DampAngle(b.Yaw, newYaw, 4f, dt);
                b.Bank = MathX.Damp(b.Bank, MathX.Clamp(-dy * 1.2f, -0.7f, 0.7f), 4f, dt);
            }
            b.Pitch = MathX.Damp(b.Pitch, (float)Math.Atan2(b.Velocity.Y, Math.Max(2f, hs)) * 0.7f, 4f, dt);
            b.Flapping = b.Velocity.Y > -0.5f || hd < 6f;
            return hd < 0.4f && Math.Abs(dest.Y - b.Position.Y) < 0.5f;
        }

        // ======================= Transitions =======================
        void SetState(NpcBird b, NpcState s, float duration)
        {
            b.State = s; b.StateTime = 0; b.StateDuration = duration; b.SubTimer = 0;
            if (s != NpcState.Flying && s != NpcState.Flee && s != NpcState.Curious && s != NpcState.Attack) { b.Flapping = false; b.Bank = 0; b.Pitch = 0; }
            if (s == NpcState.Foraging) b.Target = b.Position;
        }

        void NextActivity(NpcBird b, bool active, bool awayFromPlayer = false)
        {
            var def = b.Def;
            Vector3? avoid = awayFromPlayer ? _ctx.PlayerPos : (Vector3?)null;
            if (!active)
            {
                // inactive time of day: rest on a perch (owls by day, others at night). Not sleeping — just resting.
                int p = FindPerch(b, b.Position, 60f, avoid);
                if (p >= 0 && Vector3.Distance(_world.Perches[p].Position, b.Position) > 1f) { FlyTo(b, _world.Perches[p].Position, NpcState.Perched, _world.Perches[p].Yaw); return; }
                if (Blocked(b.Position.X, b.Position.Z)) { FlyTo(b, PickSpot(def), NpcState.Foraging, 0); return; }
                SetState(b, b.Position.Y - _world.GroundHeight(b.Position.X, b.Position.Z) > 0.5f ? NpcState.Perched : NpcState.Resting, _rng.Range(20f, 40f));
                return;
            }
            float r = _rng.NextFloat();
            if (b.Group >= 0)
            {
                // geese: walk around the anchor; sometimes the anchor moves
                if (r < 0.15f) { b.Anchor = PickSpot(def); FlyTo(b, b.Anchor + new Vector3(_rng.Range(-3f, 3f), 0, _rng.Range(-3f, 3f)), NpcState.Foraging, 0); }
                else SetState(b, r < 0.85f ? NpcState.Foraging : NpcState.Resting, _rng.Range(15f, 40f));
                return;
            }
            if (r < def.GroundTime)
            {
                // forage somewhere nearby (or far if fleeing)
                Vector3 spot = b.Position + new Vector3(_rng.Range(-40f, 40f), 0, _rng.Range(-40f, 40f));
                if (awayFromPlayer) spot = b.Position + Vector3.Normalize(new Vector3(b.Position.X - _ctx.PlayerPos.X, 0, b.Position.Z - _ctx.PlayerPos.Z) + new Vector3(0.01f, 0, 0)) * 40f;
                spot.X = MathX.Clamp(spot.X, -_world.HalfSizeX + 20, _world.HalfSizeX - 20);
                spot.Z = MathX.Clamp(spot.Z, -_world.HalfSizeZ + 20, _world.HalfSizeZ - 20);
                if (Array.IndexOf(def.Regions, _world.RegionAt(spot.X, spot.Z)) < 0 || Blocked(spot.X, spot.Z)) spot = PickSpot(def);
                FlyTo(b, Ground(spot), NpcState.Foraging, 0);
                return;
            }
            if (r < def.GroundTime + 0.12f && _world.Nests.Count > 0 && !awayFromPlayer)
            {
                // visit a nest of this species if one exists nearby
                int best = -1; float bd = 150f;
                for (int i = 0; i < _world.Nests.Count; i++)
                {
                    var n = _world.Nests[i];
                    if (n.Species != null && n.Species != def.Id) continue;
                    float d = Vector3.Distance(n.Position, b.Position);
                    if (d < bd) { bd = d; best = i; }
                }
                if (best >= 0) { b.Anchor = _world.Nests[best].Position + new Vector3(0, 0.1f, 0); FlyTo(b, b.Anchor, NpcState.NestVisit, 0); return; }
            }
            int perch = FindPerch(b, b.Position, awayFromPlayer ? 120f : 70f, avoid);
            if (perch >= 0) { FlyTo(b, _world.Perches[perch].Position, NpcState.Perched, _world.Perches[perch].Yaw); return; }
            if (Blocked(b.Position.X, b.Position.Z)) { FlyTo(b, PickSpot(def), NpcState.Foraging, 0); return; }
            SetState(b, NpcState.Resting, _rng.Range(8f, 20f));
        }

        void FlyTo(NpcBird b, Vector3 dest, NpcState arrive, float arriveYaw)
        {
            b.Target = dest; b.ArriveState = arrive; b.TargetYaw = arriveYaw;
            b.CruiseAltitude = _rng.Range(8f, 18f);
            SetState(b, NpcState.Flying, 0);
            b.Flapping = true;
        }

        void StartAlert(NpcBird b)
        {
            if (b.State == NpcState.Flee || b.State == NpcState.Flying) return;
            if (b.State != NpcState.Alert) b.ResumeState = b.State == NpcState.Curious ? NpcState.Foraging : b.State;
            SetState(b, NpcState.Alert, _rng.Range(1.5f, 3.5f));
        }

        void StartCurious(NpcBird b, float duration)
        {
            if (b.State == NpcState.Flee) return;
            b.ResumeState = b.State;
            SetState(b, NpcState.Curious, duration);
            b.Flapping = b.Position.Y - _world.GroundHeight(b.Position.X, b.Position.Z) > 0.4f;
        }

        public void StartFlee(NpcBird b) { StartFlee(b, false); }

        void StartFlee(NpcBird b, bool force)
        {
            if (b.State == NpcState.Flee) return;
            if (!force && (b.State == NpcState.KnockedOut || b.State == NpcState.Attack)) return;
            Vector3 away = b.Position - _ctx.PlayerPos; away.Y = 0;
            away = MathX.SafeNormalize(away, new Vector3(1, 0, 0));
            float a = _rng.Range(-0.6f, 0.6f);
            away = new Vector3(away.X * (float)Math.Cos(a) - away.Z * (float)Math.Sin(a), 0, away.X * (float)Math.Sin(a) + away.Z * (float)Math.Cos(a));
            Vector3 dest = b.Position + away * _rng.Range(30f, 55f);
            dest.X = MathX.Clamp(dest.X, -_world.HalfSizeX + 15, _world.HalfSizeX - 15);
            dest.Z = MathX.Clamp(dest.Z, -_world.HalfSizeZ + 15, _world.HalfSizeZ - 15);
            dest.Y = _world.GroundHeight(dest.X, dest.Z) + _rng.Range(10f, 20f);
            b.Target = dest; b.ArriveState = NpcState.Perched;
            b.CruiseAltitude = _rng.Range(12f, 22f);
            SetState(b, NpcState.Flee, 0);
            b.Flapping = true;
            b.ReactCooldown = 4f;
            Emit("birds/flock_takeoff", b.Position, 0.6f, _rng.Range(0.9f, 1.15f));
            if (b.Def.Alarmist)
            {
                Emit("birds/alarm", b.Position, 1f, _rng.Range(0.95f, 1.1f));
                foreach (var o in Birds)
                {
                    if (o == b || o.State == NpcState.Flee || Vector3.DistanceSquared(o.Position, b.Position) > 20f * 20f) continue;
                    if (_rng.Chance(0.4f)) StartFlee(o); else StartAlert(o);
                }
            }
            if (b.Group >= 0)
                foreach (var o in Birds)
                    if (o != b && o.Group == b.Group && o.State != NpcState.Flee) StartFlee(o);
        }

        void EmitCall(NpcBird b, Vector3 towards, float volume)
        {
            Emit(b.Def.Call, b.Position, volume, _rng.Range(0.92f, 1.08f));
        }

        void Emit(string id, Vector3 pos, float volume, float pitch)
        {
            if (Vector3.Distance(pos, _ctx.PlayerPos) > SoundDistance) return;
            Sounds.Add(new NpcSound { Id = id, Position = pos, Volume = volume, Pitch = pitch });
        }

        public int CountInState(NpcState s) { int n = 0; foreach (var b in Birds) if (b.State == s) n++; return n; }
    }
}

namespace BirdGame.Gameplay
{
    public static class NpcManagerExtensions
    {
        /// <summary>Performance test helper (--set npcdemo=flock): 40 birds of all species standing 4-34 m in front of the player.</summary>
        public static void GatherFlock(this NpcManager m, Vector3 center, float yaw, Func<float, float, float> ground)
        {
            const int N = 40;
            for (int k = 0; k < N && m.Birds.Count >= N; k++)
            {
                var b = m.Birds[k * m.Birds.Count / N];
                float a = yaw + ((k * 7 % N) / (float)N - 0.5f) * 1.1f, r = 4f + 30f * k / N;
                var p = center + new Vector3((float)Math.Sin(a) * r, 0, (float)Math.Cos(a) * r);
                p.Y = ground(p.X, p.Z);
                b.Position = p; b.Anchor = p; b.Target = p; b.Yaw = a + 2f;
                b.State = NpcState.Foraging; b.StateTime = 0; b.StateDuration = 60f; b.SubTimer = 2f;
                b.Flapping = false; b.Velocity = Vector3.Zero; b.ReactCooldown = 30f;
            }
        }

        /// <summary>Test/screenshot helper (--set npcdemo=1): places one bird of every species foraging around a point.</summary>
        public static void GatherNear(this NpcManager m, Vector3 center, Func<float, float, float> ground)
        {
            var done = new System.Collections.Generic.HashSet<string>();
            int k = 0;
            foreach (var b in m.Birds)
            {
                if (done.Contains(b.Def.Id)) continue;
                done.Add(b.Def.Id);
                float a = k * 1.05f + 0.4f, r = 3.2f + (k % 2) * 1.6f;
                var p = center + new Vector3((float)Math.Sin(a) * r, 0, (float)Math.Cos(a) * r);
                p.Y = ground(p.X, p.Z);
                b.Position = p; b.Anchor = p; b.Target = p;
                b.Yaw = a + 3.14f;
                b.State = NpcState.Foraging; b.StateTime = 0; b.StateDuration = 60f; b.SubTimer = 2f;
                b.Flapping = false; b.Velocity = Vector3.Zero; b.ReactCooldown = 30f;
                k++;
            }
        }
    }
}

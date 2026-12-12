using LabyrinthOfEndless.Maze.Generation;
using UnityEngine;

namespace LabyrinthOfEndless.Wildlife
{
    /// <summary>
    /// A flock of 3 to 9 ravens and what it is doing (<see cref="RavenFlockState"/>). The field
    /// decides when it rises and where it lands; the flock moves its birds every frame: seated
    /// birds look about, hop and bob their tails, flying birds steer after a moving point on
    /// their path (a circle over a place, a seat, a far exit) with flapping and gliding wings.
    /// Positions are in the scene; <see cref="Shift"/> moves everything with the world.
    /// </summary>
    public sealed class RavenFlock
    {
        public const int MaxBirds = RavenPerches.MaxFlock;

        private const float BodyLift = 0.14f;
        private const float MaxSpeed = 11.5f;
        private const float Acceleration = 10f;
        private const float SeatSnap = 0.2f;
        private const float Gravity = 9.81f;

        public readonly RavenBird[] Birds = new RavenBird[MaxBirds];

        /// <summary>Stable id: the home perch's id, or the gathering key for a flock over a body.</summary>
        public long Id;
        public RavenPerch Home;
        public RavenPerch Perch;
        public RegionData PerchRegion;
        public int Count;
        public RavenFlockState State;
        public float Timer;
        public float CircleSeconds;

        /// <summary>Ground under the place the flock circles over.</summary>
        public Vector3 Anchor;
        public float AnchorHeight;
        public Vector3 Exit;
        public Vector3 Cause;
        public bool Silent;
        public bool Gathering;
        public long GatherKey;
        public RavenAway AwayReason;
        public float ReturnAt;
        public float NextCall;
        public float PendingStartle = -1f;
        public Vector3 PendingCause;
        public bool PendingByPlayer;
        public uint Seed;
        private uint _rng;

        /// <summary>Middle of the seats (scene), where triggers are measured from.</summary>
        public Vector3 SeatCentre;

        public bool IsActive => State != RavenFlockState.Away;

        public void Reset(long id, RavenPerch home, uint seed, int count)
        {
            Id = id;
            Home = home;
            Perch = null;
            PerchRegion = null;
            Count = Mathf.Clamp(count, 0, MaxBirds);
            State = RavenFlockState.Away;
            Timer = 0f;
            Silent = false;
            Gathering = false;
            GatherKey = 0;
            AwayReason = RavenAway.None;
            PendingStartle = -1f;
            Seed = seed;
            _rng = seed | 1u;
            for (int i = 0; i < MaxBirds; i++)
            {
                uint s = Hash(seed + (uint)i * 0x9E3779B9u);
                Birds[i] = new RavenBird
                {
                    Seed = s,
                    Brightness = 0.85f + 0.3f * RavenRules.Unit(s),
                    CircleRadius = 6f + 9f * RavenRules.Unit(s ^ 0x1234u),
                    CirclePhase = 6.2831853f * RavenRules.Unit(s ^ 0x5678u),
                    CircleSpeed = 6.5f + 2.5f * RavenRules.Unit(s ^ 0x9ABCu),
                    CircleHeight = 7f + 9f * RavenRules.Unit(s ^ 0xDEF0u),
                };
            }
        }

        public float Random01()
        {
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / 16777216f;
        }

        public float Range(float a, float b)
        {
            return a + (b - a) * Random01();
        }

        // ---- Seats ----

        /// <summary>Puts every bird straight onto the seats (scene space), seated: a flock found sitting.</summary>
        public void SitAt(RavenPerch perch, RegionData region, Vector3[] seats, float[] yaws, int count, float now)
        {
            Perch = perch;
            PerchRegion = region;
            Count = Mathf.Min(Count, count);
            State = RavenFlockState.Perched;
            Timer = 0f;
            for (int i = 0; i < Count; i++)
            {
                ref RavenBird b = ref Birds[i];
                b.Seat = seats[i];
                b.SeatYaw = yaws[i];
                b.Position = seats[i];
                b.Velocity = Vector3.zero;
                b.Seated = true;
                b.HopTime = -1f;
                b.NextLook = now + Range(0.2f, 3f);
                b.NextHop = now + Range(2f, 9f);
                b.NextRuffle = now + Range(3f, 12f);
                b.Ruffle = 1f;
                b.HeadYaw = b.HeadYawTarget = Range(-0.8f, 0.8f);
            }

            UpdateSeatCentre();
        }

        /// <summary>Sends the flock to land on new seats (scene space).</summary>
        public void LandAt(RavenPerch perch, RegionData region, Vector3[] seats, float[] yaws, int count)
        {
            Perch = perch;
            PerchRegion = region;
            Count = Mathf.Min(Count, count);
            State = RavenFlockState.Landing;
            Timer = 0f;
            for (int i = 0; i < Count; i++)
            {
                Birds[i].Seat = seats[i];
                Birds[i].SeatYaw = yaws[i];
            }

            UpdateSeatCentre();
        }

        public void UpdateSeatCentre()
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < Count; i++)
            {
                sum += Birds[i].Seat;
            }

            SeatCentre = Count > 0 ? sum / Count : Vector3.zero;
        }

        // ---- Rising ----

        /// <summary>The flock rises: every bird leaves its seat within a second and climbs; then it circles over <paramref name="anchor"/>.</summary>
        public void Startle(Vector3 cause, Vector3 anchor, float now, bool silent)
        {
            Cause = cause;
            Anchor = anchor;
            AnchorHeight = 0f;
            Silent = silent;
            State = RavenFlockState.Circling;
            Timer = 0f;
            CircleSeconds = RavenRules.CircleSeconds(Seed ^ (uint)(now * 10f));
            Vector3 away = SeatCentre - cause;
            away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            for (int i = 0; i < Count; i++)
            {
                ref RavenBird b = ref Birds[i];
                if (b.Seated)
                {
                    b.Delay = i == 0 ? 0f : Range(0.02f, 0.75f);
                    b.Velocity = Vector3.zero;
                    b.HopTime = -1f;
                    b.Position = b.Seat;
                }

                // Take off away from the cause and up, each a little differently.
                b.HopFrom = away * Range(1.5f, 3.2f) + new Vector3(Range(-1.4f, 1.4f), Range(3.6f, 5.2f), Range(-1.4f, 1.4f));
            }
        }

        /// <summary>The flock flies off toward <paramref name="exit"/> and is gone once out of sight.</summary>
        public void Leave(Vector3 exit, float now, bool silent)
        {
            if (State == RavenFlockState.Perched)
            {
                Startle(SeatCentre - (exit - SeatCentre).normalized * 5f, SeatCentre, now, silent);
            }

            Exit = exit;
            Silent = silent;
            State = RavenFlockState.Leaving;
            Timer = 0f;
        }

        /// <summary>Puts a flock that was away at a far point in the air, from where it can fly in.</summary>
        public void AppearAt(Vector3 point)
        {
            for (int i = 0; i < Count; i++)
            {
                ref RavenBird b = ref Birds[i];
                b.Seated = false;
                b.Delay = 0f;
                b.Position = point + new Vector3(Range(-4f, 4f), Range(-2f, 2f), Range(-4f, 4f));
                b.Velocity = Vector3.zero;
                b.HopTime = -1f;
            }
        }

        /// <summary>The flock circles silently over a body.</summary>
        public void GatherOver(Vector3 ground)
        {
            Anchor = ground;
            AnchorHeight = 9f;
            Silent = true;
            State = RavenFlockState.Gathering;
            Timer = 0f;
        }

        public void Shift(Vector3 offset)
        {
            for (int i = 0; i < MaxBirds; i++)
            {
                Birds[i].Seat += offset;
                Birds[i].Position += offset;
                Birds[i].HopFrom += Birds[i].Seated && Birds[i].HopTime >= 0f ? offset : Vector3.zero;
            }

            SeatCentre += offset;
            Anchor += offset;
            Exit += offset;
            Cause += offset;
            PendingCause += offset;
        }

        // ---- Every frame ----

        /// <summary>Moves the birds by <paramref name="dt"/>. Returns true once every bird sits (after landing).</summary>
        public bool Simulate(float dt, float now, bool night)
        {
            if (State == RavenFlockState.Away || dt <= 0f)
            {
                return false;
            }

            Timer += dt;
            bool allSeated = true;
            for (int i = 0; i < Count; i++)
            {
                ref RavenBird b = ref Birds[i];
                if (b.Seated)
                {
                    if (State == RavenFlockState.Perched || State == RavenFlockState.Landing)
                    {
                        Sit(ref b, dt, now, night);
                        continue;
                    }

                    b.Delay -= dt;
                    if (b.Delay > 0f)
                    {
                        Sit(ref b, dt, now, night);
                        allSeated = false;
                        continue;
                    }

                    TakeOff(ref b);
                }

                allSeated = false;
                Fly(ref b, dt, i);
            }

            return State == RavenFlockState.Landing && allSeated;
        }

        private void TakeOff(ref RavenBird b)
        {
            b.Seated = false;
            b.Position = b.Seat + Vector3.up * BodyLift;
            b.Velocity = b.HopFrom;
            b.Yaw = b.SeatYaw;
            b.FlapAmplitude = 0.9f;
            b.FlapRate = 6.2831853f * 4.2f;
            b.FlapPhase = Range(0f, 6.28f);
            b.Gliding = false;
            b.GlideTimer = Range(1.2f, 2.2f);
            b.HopTime = 1.1f;
        }

        private void Sit(ref RavenBird b, float dt, float now, bool night)
        {
            // Looking about: quick glances, slower at night, when the birds sit hunched.
            if (now >= b.NextLook)
            {
                // By day the head is never still for long: wide glances, now and then a peck down and a flick of the tail,
                // so even a small bird seen from 10 m below shows life.
                b.NextLook = now + (night ? Range(5f, 14f) : Range(0.5f, 2.2f));
                b.HeadYawTarget = Random01() < 0.3f ? Range(-1.8f, 1.8f) : Range(-1.0f, 1.0f);
                b.HeadPitchTarget = night ? Range(0.18f, 0.32f) : Random01() < 0.25f ? Range(0.5f, 0.75f) : Range(-0.35f, 0.25f);
                if (!night && Random01() < 0.35f)
                {
                    b.TailKick = 1f;
                }
            }

            float k = 1f - Mathf.Exp(-(night ? 3f : 11f) * dt);
            b.HeadYaw += (b.HeadYawTarget - b.HeadYaw) * k;
            b.HeadPitch += (b.HeadPitchTarget - b.HeadPitch) * k;
            b.TailKick = Mathf.Max(0f, b.TailKick - dt * 2.5f);
            b.Tail = Mathf.Sin(b.TailKick * 9f) * 0.25f * b.TailKick;
            b.Shrug = Mathf.MoveTowards(b.Shrug, night ? 0.45f : 0f, dt * 2f);

            // A shake of the wings now and then (the wings lift off the back and settle).
            if (b.Ruffle < 1f)
            {
                b.Ruffle += dt / 0.7f;
                b.Shrug = Mathf.Max(b.Shrug, Mathf.Sin(Mathf.Clamp01(b.Ruffle) * Mathf.PI) * 0.8f);
            }
            else if (!night && now >= b.NextRuffle)
            {
                b.NextRuffle = now + Range(5f, 16f);
                b.Ruffle = 0f;
            }

            // A hop along the perch now and then (wall tops and towers only, by day).
            if (b.HopTime >= 0f)
            {
                b.HopTime += dt / 0.36f;
                float t = Mathf.Clamp01(b.HopTime);
                b.Position = Vector3.Lerp(b.HopFrom, b.Seat, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.2f);
                b.Shrug = Mathf.Sin(t * Mathf.PI);
                if (t >= 1f)
                {
                    b.HopTime = -1f;
                    b.Position = b.Seat;
                }
            }
            else if (!night && State == RavenFlockState.Perched && now >= b.NextHop)
            {
                b.NextHop = now + Range(3f, 10f);
                if (Perch != null && Perch.Kind != RavenPerchKind.Tree)
                {
                    Vector3 along = Perch.Along;
                    float step = Range(0.3f, 0.6f) * (Random01() < 0.5f ? -1f : 1f);
                    Vector3 next = b.Seat + along * step;
                    if (Mathf.Abs(Vector3.Dot(next - SeatCentre, along)) <= Perch.HalfLength && !Crowded(next, ref b))
                    {
                        b.HopFrom = b.Seat;
                        b.Seat = next;
                        b.HopTime = 0f;
                        if (Random01() < 0.3f)
                        {
                            b.SeatYaw += Range(-1.2f, 1.2f);
                        }
                    }
                }
            }
        }

        private bool Crowded(Vector3 seat, ref RavenBird self)
        {
            for (int i = 0; i < Count; i++)
            {
                if (Birds[i].Seed != self.Seed && (Birds[i].Seat - seat).sqrMagnitude < 0.3f * 0.3f)
                {
                    return true;
                }
            }

            return false;
        }

        private void Fly(ref RavenBird b, float dt, int index)
        {
            Vector3 target;
            Vector3 targetVelocity = Vector3.zero;
            float maxSpeed = MaxSpeed;
            bool landing = false;
            float toSeat = 0f;

            switch (State)
            {
                case RavenFlockState.Landing:
                {
                    Vector3 seatBody = b.Seat + Vector3.up * BodyLift;
                    Vector3 d = seatBody - b.Position;
                    float flat = Mathf.Sqrt(d.x * d.x + d.z * d.z);
                    toSeat = d.magnitude;
                    // Come in from above, then drop onto the seat, slowing down.
                    target = seatBody + Vector3.up * Mathf.Clamp(flat * 0.35f, 0f, 7f);
                    maxSpeed = Mathf.Clamp(toSeat * 1.3f, 1.1f, MaxSpeed);
                    landing = toSeat < 5f;
                    if (toSeat < SeatSnap)
                    {
                        b.Seated = true;
                        b.Position = b.Seat;
                        b.Velocity = Vector3.zero;
                        b.HopTime = -1f;
                        b.HeadYaw = b.HeadYawTarget = 0f;
                        b.TailKick = 1f;
                        return;
                    }

                    break;
                }

                case RavenFlockState.Leaving:
                {
                    Vector3 d = Exit - Anchor;
                    target = Exit + new Vector3(0f, b.CircleHeight * 0.5f, 0f) + (Vector3.Cross(Vector3.up, d.normalized) * (index - Count * 0.5f) * 1.6f);
                    targetVelocity = (Exit - b.Position).normalized * 10f;
                    break;
                }

                default:
                {
                    // Circling (startled) or gathering (over a body): a circle each, at its own height.
                    float speed = State == RavenFlockState.Gathering ? b.CircleSpeed * 0.85f : b.CircleSpeed;
                    float radius = State == RavenFlockState.Gathering ? b.CircleRadius * 0.9f + 4f : b.CircleRadius;
                    b.CirclePhase += speed / radius * dt;
                    float s = Mathf.Sin(b.CirclePhase);
                    float c = Mathf.Cos(b.CirclePhase);
                    float height = AnchorHeight + b.CircleHeight + Mathf.Sin(b.CirclePhase * 0.37f + b.Seed) * 1.5f;
                    target = Anchor + new Vector3(c * radius, height, s * radius);
                    targetVelocity = new Vector3(-s * speed, 0f, c * speed);
                    break;
                }
            }

            // The first second after leaving the seat: straight up and away, beating hard.
            if (b.HopTime > 0f)
            {
                b.HopTime -= dt;
                target = b.Position + b.HopFrom;
                targetVelocity = b.HopFrom;
            }

            Vector3 desired = targetVelocity + (target - b.Position) * 0.9f;
            if (desired.sqrMagnitude > maxSpeed * maxSpeed)
            {
                desired = desired.normalized * maxSpeed;
            }

            b.Velocity = Vector3.MoveTowards(b.Velocity, desired, Acceleration * dt);
            b.Position += b.Velocity * dt;

            // Facing, banking into turns, nose up when climbing.
            float horizontal = Mathf.Sqrt(b.Velocity.x * b.Velocity.x + b.Velocity.z * b.Velocity.z);
            if (horizontal > 0.4f)
            {
                float yaw = Mathf.Atan2(b.Velocity.x, b.Velocity.z) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(b.Yaw, yaw);
                float turn = Mathf.Clamp(delta, -240f * dt, 240f * dt);
                b.Yaw += turn;
                b.YawRate = Mathf.Lerp(b.YawRate, turn / dt * Mathf.Deg2Rad, 1f - Mathf.Exp(-4f * dt));
            }

            float bank = -Mathf.Atan(horizontal * b.YawRate / Gravity) * Mathf.Rad2Deg;
            b.Roll = Mathf.Lerp(b.Roll, Mathf.Clamp(bank, -55f, 55f), 1f - Mathf.Exp(-5f * dt));
            float climb = -Mathf.Atan2(b.Velocity.y, Mathf.Max(horizontal, 0.5f)) * Mathf.Rad2Deg * 0.6f;
            if (landing)
            {
                climb -= 25f * Mathf.Clamp01(1f - toSeat / 5f);
            }

            b.Pitch = Mathf.Lerp(b.Pitch, Mathf.Clamp(climb, -40f, 35f), 1f - Mathf.Exp(-5f * dt));
            Wings(ref b, dt, horizontal, landing, toSeat);
        }

        private void Wings(ref RavenBird b, float dt, float horizontal, bool landing, float toSeat)
        {
            float amplitude, rest, fold, rate;
            bool working = b.HopTime > 0f || b.Velocity.y > 0.7f || horizontal < 3.5f;
            if (landing)
            {
                float near = Mathf.Clamp01(1f - toSeat / 5f);
                amplitude = 0.55f;
                rate = 6.2831853f * 4.4f;
                rest = 0.15f + 0.35f * near;
                fold = 0.35f + 0.5f * near;
            }
            else if (working)
            {
                amplitude = 0.85f;
                rate = 6.2831853f * 3.8f;
                rest = 0.12f;
                fold = 0.1f;
            }
            else
            {
                // Ravens soar: a few beats, then a long glide on flat wings.
                b.GlideTimer -= dt;
                if (b.GlideTimer <= 0f)
                {
                    b.Gliding = !b.Gliding;
                    bool soaring = State == RavenFlockState.Gathering;
                    b.GlideTimer = b.Gliding ? Range(soaring ? 3f : 1.6f, soaring ? 7f : 4f) : Range(0.8f, 1.8f);
                }

                amplitude = b.Gliding ? 0.04f : 0.6f;
                rate = 6.2831853f * 3.1f;
                rest = b.Gliding ? 0.1f : 0.08f;
                fold = 0f;
            }

            float k = 1f - Mathf.Exp(-7f * dt);
            b.FlapAmplitude += (amplitude - b.FlapAmplitude) * k;
            b.WingRest += (rest - b.WingRest) * k;
            b.Fold += (fold - b.Fold) * k;
            b.FlapRate += (rate - b.FlapRate) * k;
            b.FlapPhase += b.FlapRate * dt;
            if (b.FlapPhase > 62.831853f)
            {
                b.FlapPhase -= 62.831853f;
            }
        }

        private static uint Hash(uint x)
        {
            x ^= x >> 16;
            x *= 0x7FEB352Du;
            x ^= x >> 15;
            x *= 0x846CA68Bu;
            x ^= x >> 16;
            return x;
        }
    }
}

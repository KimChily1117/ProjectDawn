using System;
using System.Collections.Generic;

namespace ProjectDawn.Network
{
    // 2026-12-01 (user: "커맨드에 + 랑 & 조건 넣어줘"): Held = the original .skl '&' -- the direction before it is still held down
    //  when the key after it is pressed (String/Etc.kor.str command_customzing_explain "방향키를 누르고 있으면 &가 적용됩니다.",
    //  Skill.kor.str "↑(누른상태에서) + Z" for (UP) & (SKILL)); Jump = (JUMP), the C key. Values are appended so saved settings keep
    //  their meaning. The original '+' is notation only ("↑↓→ + Z": the directions, then the action key); ',' = the next token.
    public enum SkillCommandToken
    {
        Forward, Back, Up, Down, Z, X, Space, Held, Jump
    }

    // Physical keys are kept until a match is evaluated. Facing is captured on the first
    // press of each candidate, so turning during a sequence cannot reinterpret its past.
    [Flags]
    public enum SkillCommandKeys
    {
        None = 0, Left = 1, Right = 2, Up = 4, Down = 8, Z = 16, X = 32, Space = 64, C = 128
    }

    public sealed class SkillCommandBinding
    {
        public int Skill;
        // v153 bindings of different groups (jobs) never meet in play, so they may overlap
        public int Group;
        public SkillCommandToken[] Tokens;

        public SkillCommandBinding(int skill, params SkillCommandToken[] tokens)
        {
            Skill = skill;
            Tokens = tokens;
        }
    }

    public struct SkillCommandMatch
    {
        public int Skill;
        public SkillCommandKeys Terminal;
        public int Presses; // keys pressed for this match (a leading held '&' direction is not a press)
        public SkillCommandMatch(int skill, SkillCommandKeys terminal, int presses = 0)
        {
            Skill = skill;
            Terminal = terminal;
            Presses = presses;
        }
    }

    /// <summary>Input-only recognizer. Returns skill requests; never changes combat state.</summary>
    public sealed class SkillCommandRecognizer
    {
        //  MaximumGap between two ',' keys, MaximumDuration from the first pressed key to the last. A '&' pair has no gap
        //  limit: the direction only has to be held down when the next key goes down.
        public const double MaximumGap = .55, MaximumDuration = 1.7;
        public const double TurnGrace = 4.0 / 60.0;
        const SkillCommandKeys Horizontal = SkillCommandKeys.Left | SkillCommandKeys.Right;
        const SkillCommandKeys Vertical = SkillCommandKeys.Up | SkillCommandKeys.Down;
        double turnDeadline = -1;
        SkillCommandKeys turningAxis, turningTo;
        public const int MaximumLength = 8; // keys (Held markers are not keys)
        const SkillCommandKeys Directions = SkillCommandKeys.Left | SkillCommandKeys.Right | SkillCommandKeys.Up | SkillCommandKeys.Down;
        static readonly SkillCommandKeys[] Order =
        {
            SkillCommandKeys.Left,
            SkillCommandKeys.Right,
            SkillCommandKeys.Up,
            SkillCommandKeys.Down,
            SkillCommandKeys.Z,
            SkillCommandKeys.X,
            SkillCommandKeys.Space,
            SkillCommandKeys.C
        };

        struct Press
        {
            public SkillCommandKeys Key;
            public SkillCommandKeys HeldWith;
            public int Facing;
            public double Time;
        }
        readonly List<Press> presses = new List<Press>();
        SkillCommandKeys held;
        double lastSample = -1;

        // 2026-11-21 round 15: a direction press is still waiting in the buffer (within MaximumGap / MaximumDuration of now)
        public bool DirectionPending(double now)
        {
            if (presses.Count == 0 || now - presses[presses.Count - 1].Time > MaximumGap)
            {
                return false;
            }

            // only the chain of keys that are still within MaximumGap of each other (older keys cannot continue a ',' command)
            for (int i = presses.Count - 1; i >= 0; i--)
            {
                if (now - presses[i].Time > MaximumDuration)
                {
                    break;
                }

                if ((presses[i].Key & Directions) != 0)
                {
                    return true;
                }

                if (i > 0 && presses[i].Time - presses[i - 1].Time > MaximumGap)
                {
                    break;
                }
            }

            return false;
        }

        public void Reset(SkillCommandKeys currentlyHeld = SkillCommandKeys.None)
        {
            presses.Clear();
            turnDeadline = -1;
            held = currentlyHeld;
            lastSample = -1;
        }

        /// <summary>Keys of a binding (Held markers excluded).</summary>
        public static int KeyCount(SkillCommandToken[] tokens)
        {
            int n = 0;

            if (tokens != null)
            {
                foreach (var t in tokens)
                {
                    if (t != SkillCommandToken.Held)
                    {
                        n++;
                    }
                }
            }

            return n;
        }

        // 2026-12-01 (user: "단독 버튼 커맨드로 z" -> 앞천격): the original .skl [command] "(SKILL)" alone is the Z key by itself (Z press, any direction
        //  held). Only Z is a stand-alone key; X is the basic attack, C the jump and Space stays command-only (their single-key commands are unchanged).
        public static bool IsSingleZ(SkillCommandToken[] tokens)
        {
            return tokens != null && tokens.Length == 1 && tokens[0] == SkillCommandToken.Z;
        }

        // 2026-12-01 (Blink, live skill/mage/blink.skl [command] (BUFF) alone = Space): Space is command-only in the project (no other use in a raid), so a
        //  stand-alone Space binding conflicts with nothing; the importer emits it only where the original command is (BUFF) alone and the skill is listed (ImportPcSkillCommands.py SINGLE_SPACE).
        public static bool IsSingleKey(SkillCommandToken[] tokens)
        {
            return IsSingleZ(tokens) || tokens != null && tokens.Length == 1 && tokens[0] == SkillCommandToken.Space;
        }

        static bool IsDirection(SkillCommandToken t)
        {
            return t == SkillCommandToken.Forward
                || t == SkillCommandToken.Back
                || t == SkillCommandToken.Up
                || t == SkillCommandToken.Down;
        }

        static bool IsAction(SkillCommandToken t)
        {
            return t == SkillCommandToken.Z || t == SkillCommandToken.X || t == SkillCommandToken.Space || t == SkillCommandToken.Jump;
        }

        // Call every frame, including blocked frames. Blocked input is discarded and its
        // held keys are remembered, so closing chat cannot create synthetic key presses.
        public List<SkillCommandMatch> Sample(SkillCommandKeys keys, int facing, double now,
            IReadOnlyList<SkillCommandBinding> bindings, bool enabled = true, SkillCommandKeys tapped = SkillCommandKeys.None)
        {
            var matches = new List<SkillCommandMatch>();

            if (!enabled || double.IsNaN(now) || double.IsInfinity(now))
            {
                Reset(keys);
                return matches;
            }

            if (lastSample >= 0 && now < lastSample)
            {
                presses.Clear();
                turnDeadline = -1;
            }

            lastSample = now;
            // A down/up pair between samples is a press but must not become held next frame.
            SkillCommandKeys down = (keys & ~held) | tapped;
            held = keys;
            keys |= tapped;

            // a key older than the whole-command window can no longer start or continue a command
            while (presses.Count > 0 && now - presses[0].Time > MaximumDuration)
            {
                presses.RemoveAt(0);
            }

            // Allow a short rollover only when the order of the two key-downs is known.
            // Mask the old direction for '&' checks without synthesizing another edge on release.
            if (turnDeadline >= 0 && (keys & turningAxis) != turningAxis)
            {
                if ((keys & turningAxis) != turningTo && (keys & turningAxis) != 0)
                    presses.Clear();
                turnDeadline = -1;
            }
            var conflict = ((keys & Horizontal) == Horizontal ? Horizontal : 0)
                | ((keys & Vertical) == Vertical ? Vertical : 0);
            if (conflict != 0)
            {
                var incoming = down & conflict;
                if (turnDeadline < 0 && conflict != Directions && incoming != 0 && incoming != conflict
                    && presses.Count > 0 && presses[presses.Count - 1].Key == (conflict & ~incoming)
                    && now - presses[presses.Count - 1].Time <= MaximumGap)
                {
                    turningAxis = conflict;
                    turningTo = incoming;
                    turnDeadline = now + TurnGrace;
                }
                if (turnDeadline < now || conflict != turningAxis)
                {
                    turnDeadline = -1;
                    presses.Clear();
                    return matches;
                }
                keys = (keys & ~turningAxis) | turningTo;
                down &= keys;
            }

            foreach (SkillCommandKeys key in Order)
            {
                if ((down & key) == 0)
                {
                    continue;
                }

                presses.Add(new Press { Key = key, HeldWith = keys & ~key, Facing = facing < 0 ? -1 : 1, Time = now });

                while (presses.Count > MaximumLength)
                {
                    presses.RemoveAt(0);
                }

                SkillCommandBinding best = null;
                int bestKeys = 0, bestPresses = 0;

                foreach (var binding in bindings)
                {
                    if (binding == null || binding.Tokens == null)
                    {
                        continue;
                    }

                    int n = KeyCount(binding.Tokens), used;

                    if (n < 1 || (n == 1 && !IsSingleKey(binding.Tokens)) || (used = Matches(binding.Tokens)) == 0)
                    {
                        continue;
                    }

                    if (best == null || n > bestKeys || (n == bestKeys && binding.Skill < best.Skill))
                    {
                        best = binding;
                        bestKeys = n;
                        bestPresses = used;
                    }
                }

                if (best != null)
                {
                    matches.Add(new SkillCommandMatch(best.Skill, key, bestPresses));
                    presses.Clear();
                }
            }

            return matches;
        }

        // Walks the binding backwards from the newest press. ',' = the previous token is the previous press, at most MaximumGap
        // earlier; '&' = the previous direction was held down when the later key went down (no gap limit). A leading 'D &' needs
        // no press of its own (the direction may have been held since long before, e.g. while walking).
        int Matches(SkillCommandToken[] tokens)
        {
            int last = presses.Count - 1, p = last, t = tokens.Length - 1;

            if (t < 0 || tokens[t] == SkillCommandToken.Held)
            {
                return 0;
            }

            int facing, first;
            // the facing of the candidate's first key (captured at its press) is known only after walking back
            var used = new List<KeyValuePair<int, SkillCommandToken>>();
            var heldChecks = new List<KeyValuePair<int, SkillCommandToken>>();
            used.Add(new KeyValuePair<int, SkillCommandToken>(p, tokens[t]));

            while (t > 0)
            {
                bool and = tokens[t - 1] == SkillCommandToken.Held;
                int prev = and ? t - 2 : t - 1;

                if (prev < 0)
                {
                    return 0;
                }

                var token = tokens[prev];

                if (and)
                {
                    if (!IsDirection(token))
                    {
                        return 0;
                    }

                    heldChecks.Add(new KeyValuePair<int, SkillCommandToken>(p, token));

                    if (prev == 0)
                    {
                        t = prev;
                        break;
                    } // held only: no press needed
                    if (p - 1 < 0)
                    {
                        return 0;
                    }

                    p--;
                    used.Add(new KeyValuePair<int, SkillCommandToken>(p, token));
                }
                else
                {
                    if (p - 1 < 0 || presses[p].Time - presses[p - 1].Time > MaximumGap)
                    {
                        return 0;
                    }

                    p--;
                    used.Add(new KeyValuePair<int, SkillCommandToken>(p, token));
                }

                t = prev;
            }

            first = p;
            facing = presses[first].Facing;

            if (presses[last].Time - presses[first].Time > MaximumDuration)
            {
                return 0;
            }

            foreach (var u in used)
            {
                if (ToToken(presses[u.Key].Key, facing) != u.Value)
                {
                    return 0;
                }
            }

            foreach (var h in heldChecks)
            {
                if (!HeldAs(presses[h.Key].HeldWith, h.Value, facing))
                {
                    return 0;
                }
            }

            return used.Count;
        }

        static bool HeldAs(SkillCommandKeys heldKeys, SkillCommandToken token, int facing)
        {
            foreach (SkillCommandKeys k in new[]
            {
                SkillCommandKeys.Left,
                SkillCommandKeys.Right,
                SkillCommandKeys.Up,
                SkillCommandKeys.Down
            })
            {
                if ((heldKeys & k) != 0 && ToToken(k, facing) == token)
                {
                    return true;
                }
            }

            return false;
        }

        static SkillCommandToken ToToken(SkillCommandKeys key, int facing)
        {
            switch (key)
            {
                case SkillCommandKeys.Left:
                    return facing < 0 ? SkillCommandToken.Forward : SkillCommandToken.Back;
                case SkillCommandKeys.Right:
                    return facing < 0 ? SkillCommandToken.Back : SkillCommandToken.Forward;
                case SkillCommandKeys.Up:
                    return SkillCommandToken.Up;
                case SkillCommandKeys.Down:
                    return SkillCommandToken.Down;
                case SkillCommandKeys.Z:
                    return SkillCommandToken.Z;
                case SkillCommandKeys.X:
                    return SkillCommandToken.X;
                case SkillCommandKeys.C:
                    return SkillCommandToken.Jump;
                default:
                    return SkillCommandToken.Space;
            }
        }

        public static string Validate(IReadOnlyList<SkillCommandBinding> bindings)
        {
            if (bindings == null)
            {
                return "설정이 없습니다.";
            }

            for (int i = 0; i < bindings.Count; i++)
            {
                var a = bindings[i];
                int n = a == null ? 0 : KeyCount(a.Tokens);

                if (a == null || a.Tokens == null || (n < 2 && !IsSingleKey(a.Tokens)) || n > MaximumLength)
                {
                    return "커맨드는 2~8개 키로 지정하세요. (Z 또는 Space 한 키만 단독 지정 가능)";
                }

                if (a.Skill < 1)
                {
                    return "지원하지 않는 스킬입니다."; // v153 was 30: later skills could not be bound
                }

                foreach (var token in a.Tokens)
                {
                    if (!Enum.IsDefined(typeof(SkillCommandToken), token))
                    {
                        return "지원하지 않는 키입니다.";
                    }
                }

                var end = a.Tokens[a.Tokens.Length - 1];

                if (!IsAction(end))
                {
                    return "방향키를 마지막 커맨드로 사용할 수 없습니다."; // original UI string new_skillshop_ui_str_14
                }

                for (int k = 0; k < a.Tokens.Length; k++)
                {
                    if (a.Tokens[k] == SkillCommandToken.Held
                        && (k == 0 || !IsDirection(a.Tokens[k - 1]) || k + 1 >= a.Tokens.Length || a.Tokens[k + 1] == SkillCommandToken.Held))
                    {
                        return "&는 방향키 바로 뒤, 다음 키 앞에만 쓸 수 있습니다.";
                    }
                }

                for (int j = 0; j < i; j++)
                {
                    var b = bindings[j];

                    if (a.Skill == b.Skill)
                    {
                        return "한 스킬에는 하나의 커맨드만 지정할 수 있습니다.";
                    }

                    if (a.Group != b.Group)
                    {
                        continue;
                    }

                    int common = Math.Min(a.Tokens.Length, b.Tokens.Length);
                    bool prefix = true;

                    for (int k = 0; k < common; k++)
                    {
                        if (a.Tokens[k] != b.Tokens[k])
                        {
                            prefix = false;
                            break;
                        }
                    }

                    if (prefix)
                    {
                        return "같거나 다른 커맨드의 시작 부분과 겹치는 조합은 사용할 수 없습니다.";
                    }
                }
            }

            return null;
        }
    }
}

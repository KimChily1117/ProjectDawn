using System;
using System.Linq;
using Vector2 = ProjectDawn.Combat.RaidVector;
using Mathf = ProjectDawn.Combat.RaidMath;
// 보스 패턴 "프로그램" 실행부 (바칼 외 보스의 공용 패턴 경로).
// 흐름: UpdateNetworkPattern 이 패턴을 고름 -> 1P 가 프로그램 문자열을 제안 -> 서버가 승인
//       -> BeginBossProgram 이 단계 목록을 세팅 -> UpdateBossProgram 이 매 틱 단계를 실행.
// 프로그램 문자열 형식과 검증 규칙은 BossPatternProgram.cs 참고.
namespace DnfRaidDemo
{
    public partial class RaidSimulation
    {
        // 실행 중인 패턴 번호(-1 = 없음), 시작 틱, 다음에 실행할 단계 번호.
        public int ProgramPattern = -1, ProgramStart, ProgramIndex;
        // 파싱된 단계 목록 (종류, 시작 기준 틱, 대상 슬롯).
        public BossPatternStep[] ProgramSteps = Array.Empty<BossPatternStep>();
        // 접근 단계에서 보스가 걸어갈 목표 지점과, 걷기를 멈출 틱.
        public Vector2 BossMoveTarget;
        public int BossMoveUntil;
        // 이번 틱에 서버가 승인한 프로그램 문자열 (NetworkTick 이 넣어 줌).
        private string _approvedProgram;

        // 승인된 패턴을 시작한다. 프로그램을 다시 검증하고, 통과하면 단계 목록을 세팅만 한다 (실제 공격은 UpdateBossProgram).
        void BeginBossProgram(int pattern, string program)
        {
            // 나벨은 자기 규칙으로 따로 시작한다 (RaidSimulation.Nabel.cs).
            if (IsNabel)
            {
                BeginNabelProgram(pattern, program);
                return;
            }

            // 대상·틱·단계 구성이 규칙과 다르면 시작하지 않고 PatternMissing 만 남긴다.
            if (!BossPatternProgram.Valid(
                program,
                pattern,
                SelectionOrdinal,
                SelectionRoll,
                SelectionAliveMask,
                SelectionPreviousMarkMask,
                BattlePartySize))
            {
                Emit("PatternMissing", Boss.Position, pattern, -1);
                return;
            }

            ProgramPattern = pattern;
            ProgramSteps = BossPatternProgram.Parse(program);
            ProgramIndex = 0;
            ProgramStart = TickIndex;
            _lastPattern = pattern;
            // 다음 패턴까지의 상한. 실제 공격 단계가 시작되면 그 공격 길이로 다시 정해진다.
            _patternRemaining = 12f;
            Boss.PatternName = "접근 · 패턴 준비";
            Emit("Pattern", Boss.Position, pattern, -1);
        }

        // 실행 중인 프로그램을 버린다 (아니마 기믹이 시작될 때 등에서 호출).
        void CancelBossProgram()
        {
            ProgramPattern = -1;
            ProgramSteps = Array.Empty<BossPatternStep>();
            ProgramIndex = 0;
            BossMoveUntil = 0;
        }

        // 돌진 한 번(단계 종류 4). 대상 방향으로 경기장 끝까지의 거리를 잡고, 그 길이를 움직이는 원 범위로 만든다.
        void BeginCharge(PlayerState target)
        {
            Boss.PatternName = "돌진 · 방향 고정 후 측면 회피";

            // 살아 있는 대상이 없으면 0.5초 뒤 다음 패턴으로.
            if (target == null)
            {
                _patternRemaining = .5f;
                return;
            }

            Boss.PatternName = "연속 돌진 " + (ProgramIndex - 1) + "/3 · " + (target.Id + 1) + "P 지목";
            var direction = (target.Position - Boss.Position).normalized;

            if (direction.sqrMagnitude < .001f)
            {
                direction = Vector2.left;
            }

            // 돌진 선을 경기장 경계(x ±7.5, y ±2.3)에서 자른다. 경고가 보인 뒤에는 방향을 바꾸지 않는다.
            float distance = DawnPatternRules.ChargeRange;

            if (Mathf.Abs(direction.x) > .001f)
            {
                distance = Mathf.Min(distance, ((direction.x > 0 ? 7.5f : -7.5f) - Boss.Position.x) / direction.x);
            }

            if (Mathf.Abs(direction.y) > .001f)
            {
                distance = Mathf.Min(distance, ((direction.y > 0 ? 2.3f : -2.3f) - Boss.Position.y) / direction.y);
            }

            // 이동 시간은 고정 틱(FixedStep)의 배수로 내림한다.
            distance = Mathf.Max(0, distance);
            float duration = Mathf.Max(
                FixedStep,
                (float)System.Math.Floor(distance / DawnPatternRules.ChargeSpeed / FixedStep) * FixedStep);
            var charge = Circle(
                Boss.Position,
                DawnPatternRules.ChargeRadius,
                DawnPatternRules.ChargeTell,
                duration,
                DawnPatternRules.ChargeRecovery,
                DawnPatternRules.ChargeDamage,
                "BossCharge");
            charge.TargetId = target.Id;
            charge.HitIndex = ProgramIndex - 1;
            charge.Offset = Boss.Position;
            charge.Velocity = direction * Mathf.Min(DawnPatternRules.ChargeSpeed, distance / duration);
            float end = 0;
            AddEnemy(charge, 0, ref end);
            // 다음 패턴까지 = 이 돌진이 끝나는 시간 + 0.35초.
            _patternRemaining = end + .35f;
            Emit("ChargeLocked", target.Position, target.Id, -1);
        }

        // 매 틱 호출. 시작 틱으로부터 지난 틱 수가 단계의 틱에 닿은 단계를 차례로 실행한다.
        void UpdateBossProgram()
        {
            if (IsNabel)
            {
                UpdateNabelProgram();
                return;
            }

            // 프로그램이 없거나 보스가 경직·전환 중·사망이면 기다린다. 그동안에도 틱은 흐르므로, 풀리면 시간이 지난 단계가 한꺼번에 실행될 수 있다.
            if (ProgramPattern < 0 || Boss.StaggerTime > 0 || Boss.TransitionTime > 0 || Boss.Hp <= 0)
            {
                return;
            }

            while (ProgramIndex < ProgramSteps.Length && TickIndex - ProgramStart >= ProgramSteps[ProgramIndex].Tick)
            {
                var step = ProgramSteps[ProgramIndex++];
                // 지목 대상이 죽었거나 보스 방에 없으면 가장 가까운 생존자로 바꾼다.
                var target = Players.FirstOrDefault(p => p.Id == step.Target && p.Hp > 0 && p.RoomId == BossRoomId) ?? ClosestAlivePlayer();

                // 종류 0 = 접근: 첫 공격 단계의 틱까지 대상 옆 1.7 지점으로 걸어간다.
                if (step.Kind == 0)
                {
                    BossMoveUntil = ProgramStart + ProgramSteps.First(x => x.Kind == 1 || x.Kind == 2 || x.Kind == 4).Tick;

                    if (target != null)
                    {
                        float side = Boss.Position.x >= target.Position.x ? 1 : -1;
                        BossMoveTarget = new Vector2(
                            Mathf.Clamp(target.Position.x + side * 1.7f, -6.5f, 6.5f),
                            Mathf.Clamp(target.Position.y, -2f, 2f));
                    }
                    else
                    {
                        BossMoveTarget = Boss.Position;
                    }
                }
                // 종류 1 = 기존 공격 패턴 (BeginPattern: 전방 공격, 메테오 낙인, 화염 비행 등).
                else if (step.Kind == 1)
                {
                    BossMoveUntil = 0;
                    BeginPattern(ProgramPattern, false);
                }
                // 종류 4 = 방향 고정 돌진.
                else if (step.Kind == 4)
                {
                    BossMoveUntil = 0;
                    BeginCharge(target);
                }
                // 그 밖(종류 2) = Dawn 메테오: 대상 위치에 떨어지는 타원 직격 + 지면 충격파(점프로 피함).
                else
                {
                    BossMoveUntil = 0;
                    Boss.PatternName = "Dawn 메테오 · 직격 이동 / 충격파 점프";

                    if (target != null)
                    {
                        float end = 0, fall = DawnPatternRules.StartHeight / DawnPatternRules.FallSpeed;
                        AddEnemy(
                            Ellipse(
                                target.Position,
                                new Vector2(DawnPatternRules.HalfWidth, DawnPatternRules.HalfDepth),
                                fall,
                                .12f,
                                1.5f,
                                DawnPatternRules.ImpactDamage,
                                "DawnMeteorImpact"),
                            0,
                            ref end);
                        var shock = Box(Vector2.zero, new Vector2(9, 3), fall, .14f, .5f, 16, "DawnMeteorShockwave");
                        shock.GroundOnly = true;
                        AddEnemy(shock, 0, ref end);
                        _patternRemaining = end + .6f;
                    }
                }

                // 화면 쪽에 "단계 실행" 이벤트를 알린다.
                Emit("PatternAction", Boss.Position, step.Kind, -1);
            }

            // 접근 중: 매 틱 목표를 다시 잡고 초당 4.2 속도로 다가간다.
            if (TickIndex < BossMoveUntil)
            {
                // 접근하는 동안은 이 방의 살아 있는 대상을 계속 따라간다. 방향은 공격 단계가 시작될 때 고정된다.
                var tracked = Players.FirstOrDefault(p => p.Id == ProgramSteps[0].Target && p.Hp > 0 && p.RoomId == BossRoomId)
                    ?? ClosestAlivePlayer();

                if (tracked != null)
                {
                    float side = Boss.Position.x >= tracked.Position.x ? 1 : -1;
                    BossMoveTarget = new Vector2(
                        Mathf.Clamp(tracked.Position.x + side * 1.7f, -6.5f, 6.5f),
                        Mathf.Clamp(tracked.Position.y, -2f, 2f));
                }

                var delta = BossMoveTarget - Boss.Position;

                if (delta.sqrMagnitude > .0001f)
                {
                    Boss.Position += delta.normalized * Mathf.Min(delta.magnitude, 4.2f * FixedStep);
                }
            }

            // 마지막 단계까지 실행했으면 프로그램을 비운다. 다음 패턴은 _patternRemaining 이 0 이 되면 다시 고른다.
            if (ProgramIndex >= ProgramSteps.Length)
            {
                ProgramPattern = -1;
                ProgramSteps = Array.Empty<BossPatternStep>();
            }
        }
    }
}

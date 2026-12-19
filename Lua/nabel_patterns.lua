-- Dawn's explicit reconstruction; source motifs do not establish original callback timings.
-- v66 (user pacing): random pick from the pool, never the previous pattern twice in a row.
-- Must mirror NabelPatternRules.Select exactly (server validates the proposal).
function on_nabel_pattern_requested(ctx)
    local pools = {{0,1,2},{3,0,1},{4,5,2}}
    local pool = pools[ctx.nabel_stage + 1]
    if ctx.nabel_phase == 2 and ctx.nabel_stage < 2 then pool = {0,1,2} end
    if ctx.nabel_stage == 2 and ctx.nabel_phase == 1 then pool = {0,5,2} end
    local index = ctx.roll % 3
    if pool[index + 1] == ctx.previous then
        index = (index + 1 + ((ctx.roll - ctx.roll % 3) / 3) % 2) % 3
    end
    local pattern = pool[index + 1]
    -- v109: Nabel phase 1 alternates its two source normal patterns (0 spears, 5 grid); same rule as NabelPatternRules.Select.
    if ctx.nabel_stage == 2 and ctx.nabel_phase == 1 then
        if ctx.previous == 0 then pattern = 5 elseif ctx.previous == 5 then pattern = 0 elseif ctx.roll % 2 == 0 then pattern = 0 else pattern = 5 end
    end
    -- v68: Anima phase 2's first pick after the diamond opener is always the fan pattern (0).
    if ctx.nabel_stage == 0 and ctx.nabel_phase == 2 and ctx.ordinal == 0 then pattern = 0 end
    -- v121: Anima phase 1 plays the pattern the source selection rule scheduled (same rule as NabelPatternRules.Select).
    -- v211: Anima phase 2 as well (proc.act's SET GROUP ACTION: 0 Cube_Defense, 1 Find_Cube, 2 Cube_Big_Survive); the v66 pool / v68 first
    -- pick above stay only as the unscheduled fallback, which the live raid no longer reaches in Anima phase 2.
    if ctx.nabel_stage == 0 and ctx.anima_pick ~= nil and ctx.anima_pick >= 0 and ctx.anima_pick <= 2 then pattern = ctx.anima_pick end
    -- v134: Eldir phase 1 -- the main (3 = Scan_Survival) only when proc.act scheduled it; otherwise the stand-ins 0 / 1 alternate
    -- (same rule as NabelPatternRules.Select).
    if ctx.nabel_stage == 1 and ctx.nabel_phase == 1 then
        if ctx.eldir_pick ~= nil and ctx.eldir_pick == 3 then pattern = 3
        elseif ctx.previous == 0 then pattern = 1 elseif ctx.previous == 1 then pattern = 0 elseif ctx.roll % 2 == 0 then pattern = 0 else pattern = 1 end
    end
    -- v193: the prototype (Eldir phase 2) -- the main proc.act scheduled (0 Frenzy, 1 Tower_Calling); same rule as NabelPatternRules.Select.
    if ctx.nabel_stage == 1 and ctx.nabel_phase == 2 and ctx.eldir_pick ~= nil and ctx.eldir_pick >= 0 and ctx.eldir_pick <= 1 then pattern = ctx.eldir_pick end
    local target = ctx.ordinal % ctx.player_count
    emit_pattern(pattern, ctx.start_tick)
    emit_action(0, 0, target)
    emit_action(5 + ctx.nabel_stage + (ctx.nabel_phase - 1) * 3, 36, target)
end

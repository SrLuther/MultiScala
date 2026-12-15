# Scheduling business rules

## First release requirements

- The only supported regime in the first release is 5x2: five workdays and two ordinary days off in each operational week.
- Weeks are Sunday through Saturday for the initial model and can cross month/year boundaries; monthly generation must preserve the surrounding weekly context.
- Vacation, leave, holidays, and special occurrences are not ordinary days off and need distinct representations.
- Contract hours use integer minutes. More-specific rules take precedence: date-specific exception, individual, group, department, then general setting.
- Coverage and employee constraints may make a requested schedule impossible. The system must identify conflicts and must not label an invalid result as valid or publish it as valid.
- Schedule generation is planning only. It is not an electronic time clock, payroll calculation, or legal compliance determination.

## Current MVP behavior and limits

The generator emits a draft for active employees using a deterministic 5-workday/2-off-day pattern anchored on Sunday–Saturday weeks; context from adjacent saved schedules is considered at month/year boundaries. It applies configured employee unavailability, required days off, holidays, shift rules/exceptions, daily and Sunday staffing demand, and group/subgroup minimums. It attempts to repair a demand shortfall by moving an employee's off day without breaking 5×2 or another configured demand; if no feasible move is found, generation fails and does not persist an invalid draft. Generation order is stable by employee name with ID as a tiebreaker. Draft entries can be manually changed between `work` and `off`; validation checks roster/calendar completeness, 5×2 in complete weeks, configured staffing and minute-based metrics, and publication is blocked for errors. Published entries are immutable and expose a reduced public projection.

Limits remain: the generator is a bounded heuristic, not a complete solver; it does not prove every feasible assignment, apply monthly inversion/fair Sunday cycles comprehensively, provide a complete official holiday catalogue, or certify legal compliance. Daily/weekly/monthly metrics and observed rest are consultative, particularly when persisted shift-time snapshots are missing. Local law, activity, CCT/ACT and exceptions require qualified review. The scenarios and known gaps are in [the traceability matrix](./REQUIREMENTS_TRACEABILITY.md); API details are in [the API contract](../src/MultiScala.Api/API_CONTRACT.md).

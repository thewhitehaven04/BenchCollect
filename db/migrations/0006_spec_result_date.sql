-- Backfill spec_result.result_date from the test date embedded in the standard SPEC
-- result key, cpu{suiteYear}-YYYYMMDD-NNNNN. The date is a real calendar date on or
-- after the suite year; unparseable, malformed or impossible keys stay null and never
-- fail the migration. Rows that already carry a date are left untouched so the script
-- is safe on a partially or fully backfilled database. Forward-only.

with matched as (
    select sr.result_id,
           regexp_match(r.result_key, '^cpu([0-9]{4})-([0-9]{4})([0-9]{2})([0-9]{2})-[0-9]{5}$') as parts
      from spec_result sr
      join result r on r.id = sr.result_id
     where sr.result_date is null
),
parsed as (
    select result_id,
           (parts[1])::int as suite_year,
           (parts[2])::int as year,
           (parts[3])::int as month,
           (parts[4])::int as day
      from matched
     where parts is not null
)
update spec_result sr
   set result_date = make_date(parsed.year, parsed.month, parsed.day)
 from parsed
 where parsed.result_id = sr.result_id
   and parsed.suite_year >= 1
   and parsed.year >= parsed.suite_year
   and parsed.month between 1 and 12
   and parsed.day between 1 and (
       case
           when parsed.month in (1, 3, 5, 7, 8, 10, 12) then 31
           when parsed.month in (4, 6, 9, 11) then 30
           when parsed.month = 2
                and ((parsed.year % 4 = 0 and parsed.year % 100 <> 0)
                     or parsed.year % 400 = 0) then 29
           when parsed.month = 2 then 28
           else 0
       end
   );

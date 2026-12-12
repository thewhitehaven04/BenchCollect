-- The subtest vocabulary becomes suite-scoped: SPEC CPU 2017 and 2026 publish different
-- test sets, and the same code may exist in more than one suite. Rows keep their ids so
-- measurement foreign keys survive; the view is dropped first and recreated last.
-- Forward-only.

drop view v_quality_issue;

create table spec_subtest (
    id          uuid primary key,
    code        text not null,
    name        text not null,
    language    compiler_language,
    component   spec_component not null,
    suite       text not null,
    unique (suite, code)
);

insert into spec_subtest (id, code, name, language, component, suite)
select id,
       code,
       name,
       language,
       case when left(code, 1) = '8' then 'fp'::spec_component else 'int'::spec_component end,
       'SPEC CPU 2026'
  from spec_cpu_2026_subtest;

create table spec_subtest_measurement (
    measurement_id uuid not null references measurement (id) on delete cascade,
    subtest_id     uuid not null references spec_subtest (id) on delete restrict,
    value          numeric check (value is null or value >= 0),
    value_raw      text,
    status         measurement_status not null,
    primary key (measurement_id, subtest_id),
    check (status <> 'ok' or value is not null)
);

insert into spec_subtest_measurement (measurement_id, subtest_id, value, value_raw, status)
select measurement_id, subtest_id, value, value_raw, status
  from spec_cpu_2026_subtest_measurement;

drop table spec_cpu_2026_subtest_measurement;
drop table spec_cpu_2026_subtest;

create view v_quality_issue as
select sm.measurement_id,
       'aggregate_vs_subtests'::text as kind,
       m.value                       as aggregate_value,
       round(exp(avg(ln(s.value)))::numeric, 6) as computed_value,
       'aggregate differs from geomean of its subtests'::text as detail
  from spec_subtest_measurement s
  join measurement m on m.id = s.measurement_id
  join spec_measurement sm on sm.measurement_id = m.id
 where s.status = 'ok' and s.value > 0 and m.status = 'ok' and m.value > 0
 group by sm.measurement_id, m.value
having m.value <> round(exp(avg(ln(s.value)))::numeric, 6)

union all

select s.measurement_id,
       'subtest_component'::text as kind,
       m.value                   as aggregate_value,
       s.value                   as computed_value,
       'subtest component contradicts its aggregate'::text as detail
  from spec_subtest_measurement s
  join measurement m on m.id = s.measurement_id
  join spec_benchmark sb on sb.measurement_id = m.id
  join spec_subtest t on t.id = s.subtest_id
 where t.component <> sb.component;

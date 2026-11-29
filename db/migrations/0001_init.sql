-- BenchCollect canonical model.
-- Twenty-eight tables in six groups, eighteen enum types, two views plus the
-- quality report. Reasoning: docs/plan.md and docs/decisions.md D22-D34.
--
-- DbUp applies each script in one transaction, so every new enum value needs its
-- own migration file; a type is never altered inside 0001.

-- ---------------------------------------------------------------------------
-- Enum types
-- ---------------------------------------------------------------------------

-- Labels that the user reads keep vendor casing: LGA4677, AM5, sTR5.
create type socket_type as enum (
    'LGA1200', 'LGA1700', 'LGA1851', 'LGA3647', 'LGA4189', 'LGA4677',
    'LGA7529', 'AM4', 'AM5', 'sTR5', 'SP3', 'SP5', 'SP6', 'BGA', 'other'
);

create type platform_kind as enum ('server', 'desktop', 'mobile', 'embedded', 'other');
create type cpu_segment as enum ('server', 'desktop', 'mobile', 'embedded', 'unknown');
create type isa_family as enum ('x86', 'arm', 'riscv', 'other');
create type benchmark_aggregation as enum ('geomean', 'arithmetic_mean', 'sum', 'ratio', 'none');
create type benchmark_direction as enum ('higher_better', 'lower_better', 'neutral');
create type measurement_status as enum ('ok', 'not_run', 'estimate', 'invalid');
create type fetch_kind as enum ('robots', 'quarter_index', 'result_csv', 'result_cfg', 'listing');
create type fetch_status as enum ('pending', 'fetching', 'fetched', 'parsed', 'failed', 'skipped');
create type power_scope as enum ('socket', 'package', 'platform', 'system', 'unknown');
create type power_nature as enum ('vendor_limit', 'vendor_declared', 'measured');
create type name_kind as enum ('cpu', 'platform', 'compiler_family', 'isa', 'other');
create type curation_status as enum ('pending', 'mapped', 'created', 'ambiguous', 'ignored');
create type compiler_language as enum ('c', 'cpp', 'fortran');
create type dram_form as enum ('dimm', 'rdimm', 'lrdimm', 'udimm', 'sodimm', 'other');
create type dram_rank as enum ('single', 'dual', 'quad', 'octal', 'unknown');
create type spec_component as enum ('int', 'fp');
create type spec_mode as enum ('rate', 'speed');

-- ---------------------------------------------------------------------------
-- Vocabulary
-- ---------------------------------------------------------------------------

create table vendor (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,
    term        text not null,
    created_at  timestamptz not null default now()
);

create table isa (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,
    name        text not null,
    family      isa_family not null,
    created_at  timestamptz not null default now()
);

-- `alias` is the normalised token: lower-cased, no spaces, no separators.
create table isa_alias (
    alias       text primary key
                check (alias = lower(alias) and alias = btrim(alias))
                check (alias !~ '[ _-]'),
    display     text not null,
    isa_id      uuid not null references isa (id) on delete restrict
);

create table power_kind (
    id                          uuid primary key default gen_random_uuid(),
    code                        text not null unique,
    term                        text not null,
    definition                  text not null,
    scope                       power_scope not null,
    nature                      power_nature not null,
    comparable_across_vendors   boolean not null,
    created_at                  timestamptz not null default now()
);

create table benchmark (
    id              uuid primary key default gen_random_uuid(),
    code            text not null unique,
    suite           text not null,
    name            text not null,
    aggregation     benchmark_aggregation not null,
    unit            text not null,
    direction       benchmark_direction not null,
    created_at      timestamptz not null default now()
);

create table compiler_family (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,
    term        text not null,
    created_at  timestamptz not null default now()
);

-- Phrase aliases are allowed here, so only whitespace and case are normalised.
create table compiler_family_alias (
    alias       text primary key
                check (alias = lower(alias) and alias = btrim(alias)),
    display     text not null,
    family_id   uuid not null references compiler_family (id) on delete restrict
);

create table compiler_release (
    id          uuid primary key default gen_random_uuid(),
    family_id   uuid not null references compiler_family (id) on delete restrict,
    major       integer not null check (major >= 0),
    minor       integer not null check (minor >= 0),
    unique (family_id, major, minor)
);

create table spec_cpu_2026_subtest (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,
    name        text not null,
    language    compiler_language
);

-- ---------------------------------------------------------------------------
-- Product
-- ---------------------------------------------------------------------------

create table cpu (
    id            uuid primary key default gen_random_uuid(),
    vendor_id     uuid not null references vendor (id) on delete restrict,
    model         text not null,
    family        text,
    codename      text,
    segment       cpu_segment not null default 'unknown',
    isa_id        uuid not null references isa (id) on delete restrict,
    cores         integer check (cores > 0),
    threads       integer check (threads > 0),
    base_mhz      integer check (base_mhz > 0),
    boost_mhz     integer check (boost_mhz > 0),
    socket        socket_type,
    part_number   text,
    launch_date   date,
    source_url    text not null,
    created_at    timestamptz not null default now(),
    check (threads is null or cores is null or threads >= cores),
    check (boost_mhz is null or base_mhz is null or boost_mhz >= base_mhz)
);

create unique index cpu_identity on cpu (vendor_id, lower(btrim(model)));
create unique index cpu_part_number on cpu (part_number) where part_number is not null;

create table cpu_alias (
    alias       text primary key
                check (alias = lower(alias) and alias = btrim(alias)),
    display     text not null,
    cpu_id      uuid not null references cpu (id) on delete restrict
);

create table cpu_power (
    id          uuid primary key default gen_random_uuid(),
    cpu_id      uuid not null references cpu (id) on delete cascade,
    kind_id     uuid not null references power_kind (id) on delete restrict,
    watts       numeric(10, 2) not null check (watts > 0),
    variant     text,
    note        text,
    source_url  text not null,
    created_at  timestamptz not null default now(),
    unique nulls not distinct (cpu_id, kind_id, variant)
);

create table platform (
    id          uuid primary key default gen_random_uuid(),
    vendor_id   uuid not null references vendor (id) on delete restrict,
    model       text not null,
    kind        platform_kind not null default 'other',
    source_url  text,
    created_at  timestamptz not null default now()
);

create unique index platform_identity on platform (vendor_id, lower(btrim(model)));

create table platform_alias (
    alias       text primary key
                check (alias = lower(alias) and alias = btrim(alias)),
    display     text not null,
    platform_id uuid not null references platform (id) on delete restrict
);

-- ---------------------------------------------------------------------------
-- Component
-- ---------------------------------------------------------------------------

create table dram (
    id            uuid primary key default gen_random_uuid(),
    generation    text not null,
    speed_mts     integer not null check (speed_mts > 0),
    capacity_gb   integer not null check (capacity_gb > 0),
    form          dram_form not null default 'other',
    rank          dram_rank not null default 'unknown',
    unique nulls not distinct (generation, speed_mts, capacity_gb, form, rank)
);

create table configuration_dram (
    configuration_id uuid not null,
    dram_id          uuid not null references dram (id) on delete restrict,
    count            integer not null check (count > 0),
    primary key (configuration_id, dram_id)
);

-- ---------------------------------------------------------------------------
-- Publication
-- ---------------------------------------------------------------------------

create table result (
    id          uuid primary key default gen_random_uuid(),
    source      text not null,
    result_key  text not null,
    created_at  timestamptz not null default now(),
    unique (source, result_key)
);

create table spec_result (
    result_id   uuid primary key references result (id) on delete cascade,
    quarter     text not null,
    result_date date
);

create table fetch_target (
    id              uuid primary key default gen_random_uuid(),
    host            text not null,
    url             text not null unique,
    sort_key        text not null,
    kind            fetch_kind not null,
    status          fetch_status not null default 'pending',
    attempts        integer not null default 0 check (attempts >= 0),
    claimed_by      text,
    lease_until     timestamptz,
    http_status     integer,
    content_hash    text,
    content_length  bigint,
    etag            text,
    raw_path        text,
    result_id       uuid references result (id) on delete set null,
    requested_at    timestamptz,
    fetched_at      timestamptz,
    error           text,
    created_at      timestamptz not null default now(),
    unique (host, sort_key),
    check ((claimed_by is null) = (lease_until is null)),
    check (status <> 'fetching' or lease_until is not null),
    check (status not in ('fetched', 'parsed') or content_hash is not null)
);

create index fetch_target_queue on fetch_target (host, sort_key)
    where status = 'pending';

create index fetch_target_lease on fetch_target (lease_until)
    where status = 'fetching';

-- The hash is written once for immutable result artefacts. Listing pages and
-- robots.txt may legitimately change, so their hash tracks the last fetch.
create function fetch_target_keep_content_hash() returns trigger
language plpgsql as $$
begin
    if old.kind = 'result_csv'
       and old.content_hash is not null
       and new.content_hash is distinct from old.content_hash then
        raise exception 'content_hash is write-once (url %)', old.url;
    end if;
    return new;
end;
$$;

create trigger fetch_target_content_hash_immutable
    before update on fetch_target
    for each row execute function fetch_target_keep_content_hash();

-- ---------------------------------------------------------------------------
-- Observation
-- ---------------------------------------------------------------------------

create table configuration (
    id            uuid primary key default gen_random_uuid(),
    platform_id   uuid not null references platform (id) on delete restrict,
    cpu_id        uuid not null references cpu (id) on delete restrict,
    sockets       smallint not null default 1 check (sockets > 0),
    channels      smallint check (channels > 0),
    memory_text   text,
    os            text,
    fetch_id      uuid not null references fetch_target (id) on delete restrict,
    config_hash   text not null unique,
    created_at    timestamptz not null default now()
);

-- configuration_dram is declared with the components, before configuration
-- exists; the forward reference is closed here.
alter table configuration_dram
    add constraint configuration_dram_configuration_fk
    foreign key (configuration_id) references configuration (id) on delete cascade;

create table spec_configuration_language (
    configuration_id    uuid not null references configuration (id) on delete cascade,
    language            compiler_language not null,
    compiler_release_id uuid references compiler_release (id) on delete restrict,
    build               text,
    flags               text,
    raw_string          text,
    primary key (configuration_id, language)
);

-- Append-only. Current state is v_measurement_latest.
create table measurement (
    id               uuid primary key default gen_random_uuid(),
    benchmark_id     uuid not null references benchmark (id) on delete restrict,
    configuration_id uuid not null references configuration (id) on delete restrict,
    fetch_id         uuid not null references fetch_target (id) on delete restrict,
    value            numeric,
    value_raw        text,
    status           measurement_status not null,
    workers          integer check (workers >= 0),
    created_at       timestamptz not null default now(),
    unique nulls not distinct (benchmark_id, configuration_id, workers, fetch_id),
    check (status <> 'ok' or value is not null),
    check (value is null or value >= 0)
);

create index measurement_latest on measurement (benchmark_id, configuration_id, workers, id desc);

create table spec_measurement (
    measurement_id uuid primary key references measurement (id) on delete cascade,
    metric_label   text not null,
    copies         integer check (copies >= 0),
    threads        integer check (threads >= 0)
);

create table spec_benchmark (
    measurement_id uuid primary key references measurement (id) on delete cascade,
    component      spec_component not null,
    mode           spec_mode not null,
    level          text not null check (level in ('base', 'peak'))
);

create table spec_cpu_2026_subtest_measurement (
    measurement_id uuid not null references measurement (id) on delete cascade,
    subtest_id     uuid not null references spec_cpu_2026_subtest (id) on delete restrict,
    value          numeric check (value is null or value >= 0),
    value_raw      text,
    status         measurement_status not null,
    primary key (measurement_id, subtest_id),
    check (status <> 'ok' or value is not null)
);

-- ---------------------------------------------------------------------------
-- Operational
-- ---------------------------------------------------------------------------

create table host_state (
    host             text primary key,
    crawl_delay_ms   integer not null default 0 check (crawl_delay_ms >= 0),
    min_interval_ms  integer not null default 15000 check (min_interval_ms > 0),
    next_allowed_at  timestamptz not null default '-infinity',
    last_request_at  timestamptz,
    blocked_until    timestamptz,
    updated_at       timestamptz not null default now()
);

create table ingest_job (
    id            uuid primary key default gen_random_uuid(),
    started_at    timestamptz not null default now(),
    finished_at   timestamptz,
    status        text not null default 'running'
                  check (status in ('running', 'succeeded', 'failed')),
    requests      integer not null default 0 check (requests >= 0),
    rows_loaded   integer not null default 0 check (rows_loaded >= 0),
    app_version   text,
    error         text
);

create table unmatched_name (
    id                uuid primary key default gen_random_uuid(),
    kind              name_kind not null,
    raw               text not null,
    normalized        text not null,
    occurrences       integer not null default 1 check (occurrences > 0),
    sample_result_id  uuid references result (id) on delete set null,
    status            curation_status not null default 'pending',
    first_seen_at     timestamptz not null default now(),
    last_seen_at      timestamptz not null default now(),
    unique (kind, normalized)
);

-- ---------------------------------------------------------------------------
-- Views
-- ---------------------------------------------------------------------------

-- Deliberately does not filter on status: a withdrawn value may supersede a
-- published one. v_observation filters status = 'ok' on top.
create view v_measurement_latest as
select distinct on (m.benchmark_id, m.configuration_id, m.workers)
       m.id,
       m.benchmark_id,
       m.configuration_id,
       m.fetch_id,
       m.value,
       m.value_raw,
       m.status,
       m.workers,
       f.fetched_at
  from measurement m
  join fetch_target f on f.id = m.fetch_id
 order by m.benchmark_id, m.configuration_id, m.workers, f.fetched_at desc, m.id desc;

create view v_observation as
select l.id                as measurement_id,
       c.id                as configuration_id,
       c.config_hash,
       cpu.id              as cpu_id,
       cpu.model           as cpu_model,
       v.code              as vendor_code,
       v.term              as vendor_term,
       cpu.segment,
       cpu.cores,
       cpu.threads,
       cpu.socket,
       i.code              as isa_code,
       i.name              as isa_name,
       p.id                as platform_id,
       p.model             as platform_model,
       pv.code             as platform_vendor_code,
       p.kind              as platform_kind,
       c.sockets,
       c.channels,
       c.memory_text,
       c.os,
       b.code              as benchmark_code,
       b.suite,
       b.name              as benchmark_name,
       b.aggregation,
       b.unit,
       b.direction,
       sb.component,
       sb.mode,
       sb.level,
       sm.metric_label,
       sm.copies,
       sm.threads         as spec_threads,
       l.value,
       l.value_raw,
       l.status,
       l.workers,
       r.source,
       r.result_key,
       sr.quarter,
       sr.result_date,
       l.fetch_id,
       f.url              as source_url,
       f.raw_path,
       f.content_hash,
       l.fetched_at
  from v_measurement_latest l
  join measurement m            on m.id = l.id
  join configuration c          on c.id = m.configuration_id
  join cpu                      on cpu.id = c.cpu_id
  join vendor v                 on v.id = cpu.vendor_id
  join isa i                    on i.id = cpu.isa_id
  join platform p               on p.id = c.platform_id
  join vendor pv                on pv.id = p.vendor_id
  join benchmark b              on b.id = m.benchmark_id
  left join spec_benchmark sb   on sb.measurement_id = m.id
  left join spec_measurement sm on sm.measurement_id = m.id
  join fetch_target f           on f.id = m.fetch_id
  left join result r            on r.id = f.result_id
  left join spec_result sr      on sr.result_id = r.id
 where l.status = 'ok';

-- Two published disagreements, computed not enforced. The component of a SPEC
-- subtest is its test-number family: 7xx integer, 8xx floating point.
create view v_quality_issue as
select sm.measurement_id,
       'aggregate_vs_subtests'::text as kind,
       m.value                       as aggregate_value,
       round(exp(avg(ln(s.value)))::numeric, 4) as computed_value,
       'aggregate differs from geomean of its subtests'::text as detail
  from spec_cpu_2026_subtest_measurement s
  join measurement m on m.id = s.measurement_id
  join spec_measurement sm on sm.measurement_id = m.id
 where s.status = 'ok' and s.value > 0 and m.status = 'ok' and m.value > 0
 group by sm.measurement_id, m.value
having m.value <> round(exp(avg(ln(s.value)))::numeric, 4)

union all

select s.measurement_id,
       'subtest_component'::text as kind,
       m.value                   as aggregate_value,
       s.value                   as computed_value,
       'subtest component contradicts its aggregate'::text as detail
  from spec_cpu_2026_subtest_measurement s
  join measurement m on m.id = s.measurement_id
  join spec_benchmark sb on sb.measurement_id = m.id
  join spec_cpu_2026_subtest t on t.id = s.subtest_id
 where (left(t.code, 1) = '8') <> (sb.component = 'fp');

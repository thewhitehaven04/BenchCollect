-- Slice 6: name the product kind at the read boundary. The value is a literal
-- until a second product kind exists; no table, type or backfill changes. The
-- view is recreated because a column cannot be inserted in place with
-- create or replace. Forward-only.

drop view v_observation;

create view v_observation as
select l.id                as measurement_id,
       c.id                as configuration_id,
       c.config_hash,
       cpu.id              as cpu_id,
       cpu.model           as cpu_model,
       'cpu'::text         as product_kind,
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

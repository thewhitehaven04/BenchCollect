-- Seeded vocabularies. Code depends on these resolving, so they live in a
-- migration rather than in curation files. Additions are new migration scripts.

insert into vendor (code, term) values
    ('amd',    'AMD'),
    ('intel',  'Intel'),
    ('arm',    'Arm'),
    ('apple',  'Apple'),
    ('nvidia', 'NVIDIA'),
    ('xfusion','xFusion'),
    ('other',  'Other');

insert into isa (code, name, family) values
    ('x86-64',  'x86-64',  'x86'),
    ('aarch64', 'AArch64', 'arm'),
    ('riscv64', 'RISC-V 64', 'riscv');

insert into isa_alias (alias, display, isa_id)
select v.alias, v.display, i.id
  from (values
        ('x8664',   'x86-64',  'x86-64'),
        ('amd64',   'AMD64',   'x86-64'),
        ('intel64', 'Intel 64','x86-64'),
        ('em64t',   'EM64T',   'x86-64'),
        ('x86',     'x86',     'x86-64'),
        ('arm64',   'arm64',   'aarch64'),
        ('aarch64', 'AArch64', 'aarch64'),
        ('riscv',   'RISC-V',  'riscv64'),
        ('riscv64', 'RISC-V 64','riscv64')
       ) as v (alias, display, isa_code)
  join isa i on i.code = v.isa_code;

insert into power_kind
    (code, term, definition, scope, nature, comparable_across_vendors)
values
    ('tdp', 'TDP',
     'Vendor thermal design figure; on AMD a cooler-sizing guideline, not a power limit.',
     'socket', 'vendor_declared', false),
    ('ppt', 'PPT',
     'AMD package power tracking limit: the real sustained socket power ceiling.',
     'socket', 'vendor_limit', false),
    ('pl1', 'PL1',
     'Intel sustained package power limit at base frequency.',
     'package', 'vendor_limit', false),
    ('pl2', 'PL2',
     'Intel short-duration package power limit.',
     'package', 'vendor_limit', false),
    ('ctdp', 'cTDP',
     'Configurable thermal design power: an OEM-selectable operating point.',
     'socket', 'vendor_declared', false),
    ('measured_package', 'Measured package power',
     'Power measured at the package by a third party, not declared by the vendor.',
     'package', 'measured', true);

insert into benchmark (code, suite, name, aggregation, unit, direction) values
    ('2026_int_base',  'SPEC CPU 2026', 'SPEC CPU 2026 integer base',  'geomean', 'ratio', 'higher_better'),
    ('2026_int_peak',  'SPEC CPU 2026', 'SPEC CPU 2026 integer peak',  'geomean', 'ratio', 'higher_better'),
    ('2026_fp_base',   'SPEC CPU 2026', 'SPEC CPU 2026 floating point base', 'geomean', 'ratio', 'higher_better'),
    ('2026_fp_peak',   'SPEC CPU 2026', 'SPEC CPU 2026 floating point peak', 'geomean', 'ratio', 'higher_better');

insert into compiler_family (code, term) values
    ('gcc',   'GCC'),
    ('aocc',  'AOCC'),
    ('clang', 'Clang'),
    ('icx',   'Intel oneAPI'),
    ('xlc',   'IBM XL'),
    ('nvhpc', 'NVIDIA HPC');

insert into compiler_family_alias (alias, display, family_id)
select v.alias, v.display, f.id
  from (values
        ('gcc',        'GCC',            'gcc'),
        ('gnu c',      'GNU C',          'gcc'),
        ('aocc',       'AOCC',           'aocc'),
        ('amd optimizing c/c++ compiler', 'AMD Optimizing C/C++ Compiler', 'aocc'),
        ('clang',      'Clang',          'clang'),
        ('llvm',       'LLVM',           'clang'),
        ('icx',        'Intel oneAPI',   'icx'),
        ('intel oneapi', 'Intel oneAPI', 'icx'),
        ('xlc',        'IBM XL',         'xlc'),
        ('nvhpc',      'NVIDIA HPC',     'nvhpc')
       ) as v (alias, display, family_code)
  join compiler_family f on f.code = v.family_code;

-- The int and fp test sets. Language is left null until the .cfg or the suite
-- documentation is captured; nothing resolves on it yet.
insert into spec_cpu_2026_subtest (code, name) values
    ('706.stockfish_r', 'Stockfish'),
    ('707.ntest_r',     'ntest'),
    ('708.sqlite_r',    'SQLite'),
    ('710.omnetpp_r',   'OMNeT++'),
    ('714.cpython_r',   'CPython'),
    ('721.gcc_r',       'GCC'),
    ('723.llvm_r',      'LLVM'),
    ('727.cppcheck_r',  'Cppcheck'),
    ('729.abc_r',       'ABC'),
    ('734.vpr_r',       'VPR'),
    ('735.gem5_r',      'gem5'),
    ('750.sealcrypto_r','SeaCrypt'),
    ('753.ns3_r',       'ns-3'),
    ('777.zstd_r',      'Zstandard'),
    ('800.pot3d_s',     'POT3D'),
    ('803.sph_exa_s',   'sph_exa'),
    ('809.cactus_s',    'Cactus'),
    ('811.tealeaf_s',   'TeaLeaf'),
    ('816.nab_s',       'NAB'),
    ('820.cloverleaf_s','CloverLeaf'),
    ('822.palm_s',      'PALM'),
    ('849.fotonik3d_s', 'FOTONIK3D'),
    ('857.namd_s',      'NAMD'),
    ('865.roms_s',      'ROMS'),
    ('867.nest_s',      'NEST'),
    ('872.marian_s',    'Marian'),
    ('881.neutron_s',   'Neutron');

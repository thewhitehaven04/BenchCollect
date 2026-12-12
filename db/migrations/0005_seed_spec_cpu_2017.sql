-- SPEC CPU 2017's aggregate benchmarks and its 23 subtest codes. The suite label is the
-- key the loader resolves against, so it must match Spec2017Profile.
-- Forward-only.

insert into benchmark (code, suite, name, aggregation, unit, direction) values
    ('2017_int_base', 'SPEC CPU 2017', 'SPEC CPU 2017 integer base',          'geomean', 'ratio', 'higher_better'),
    ('2017_int_peak', 'SPEC CPU 2017', 'SPEC CPU 2017 integer peak',          'geomean', 'ratio', 'higher_better'),
    ('2017_fp_base',  'SPEC CPU 2017', 'SPEC CPU 2017 floating point base',   'geomean', 'ratio', 'higher_better'),
    ('2017_fp_peak',  'SPEC CPU 2017', 'SPEC CPU 2017 floating point peak',   'geomean', 'ratio', 'higher_better');

insert into spec_subtest (id, code, name, language, component, suite) values
    (gen_random_uuid(), '500.perlbench_r',  'Perlbench',   null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '502.gcc_r',        'GCC',         null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '505.mcf_r',        'MCF',         null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '520.omnetpp_r',    'OMNeT++',     null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '523.xalancbmk_r',  'Xalancbmk',   null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '525.x264_r',       'x264',        null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '531.deepsjeng_r',  'deepsjeng',   null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '541.leela_r',      'Leela',       null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '548.exchange2_r',  'exchange2',   null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '557.xz_r',         'xz',          null, 'int', 'SPEC CPU 2017'),
    (gen_random_uuid(), '503.bwaves_r',     'Bwaves',      null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '507.cactuBSSN_r',  'CactuBSSN',   null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '508.namd_r',       'NAMD',        null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '510.parest_r',     'Parest',      null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '511.povray_r',     'POV-Ray',     null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '519.lbm_r',        'LBM',         null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '521.wrf_r',        'WRF',         null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '526.blender_r',    'Blender',     null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '527.cam4_r',       'CAM4',        null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '538.imagick_r',    'ImageMagick', null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '544.nab_r',        'NAB',         null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '549.fotonik3d_r',  'Fotonik3D',   null, 'fp',  'SPEC CPU 2017'),
    (gen_random_uuid(), '554.roms_r',       'ROMS',        null, 'fp',  'SPEC CPU 2017');

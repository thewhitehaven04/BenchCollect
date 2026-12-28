import { readdirSync, readFileSync } from 'node:fs'
import { dirname, join, relative, resolve, sep } from 'node:path'
import { describe, expect, it } from 'vitest'

const repoRoot = process.cwd()
const srcRoot = resolve(repoRoot, 'src')
const ownFile = 'components/architecture.spec.ts'

function walk(dir: string): string[] {
    const paths: string[] = []
    for (const entry of readdirSync(dir, { withFileTypes: true })) {
        const full = join(dir, entry.name)
        if (entry.isDirectory()) {
            paths.push(...walk(full))
            continue
        }
        if (!entry.name.endsWith('.ts') && !entry.name.endsWith('.vue')) continue
        const path = relative(srcRoot, full).split(sep).join('/')
        if (
            path.endsWith('.spec.ts') ||
            path === ownFile ||
            path.startsWith('api/generated/') ||
            path === 'lib/cn-tables.ts'
        )
            continue
        paths.push(path)
    }
    return paths
}

const files = walk(srcRoot)
    .sort()
    .map((path) => ({ path, source: readFileSync(join(srcRoot, path), 'utf8') }))

function specifiersOf(source: string): string[] {
    const found = new Set<string>()
    const patterns = [
        /\bfrom\s*['"]([^'"]+)['"]/g,
        /\bimport\s*['"]([^'"]+)['"]/g,
        /\bimport\s*\(\s*['"]([^'"]+)['"]\s*\)/g,
    ]
    for (const pattern of patterns) {
        for (const match of source.matchAll(pattern)) {
            const specifier = match[1]
            if (specifier) found.add(specifier)
        }
    }
    return [...found]
}

type TEdge = { file: string; specifier: string; target: string }

/**
 * Every rule matches against the resolved target, so a relative import cannot slip past a boundary an `@/` import
 * would cross: `@/data/x` becomes `src/data/x`, and `../../data/x` from `components/foo` becomes the same `src/data/x`.
 * Bare package specifiers stay as they are.
 */
function normalizeSpecifier(fromFile: string, specifier: string): string {
    if (specifier.startsWith('@/')) return `src/${specifier.slice(2)}`
    if (specifier === '.' || specifier.startsWith('./') || specifier.startsWith('../')) {
        const absolute = resolve(srcRoot, dirname(fromFile), specifier)
        return relative(repoRoot, absolute).split(sep).join('/')
    }
    return specifier
}

const edges: TEdge[] = files.flatMap((file) =>
    specifiersOf(file.source).map((specifier) => ({
        file: file.path,
        specifier,
        target: normalizeSpecifier(file.path, specifier),
    })),
)

function under(path: string, folder: string): boolean {
    return path.startsWith(`${folder}/`)
}

function isPrefix(specifier: string, prefix: string): boolean {
    return specifier === prefix || specifier.startsWith(`${prefix}/`)
}

function isInternal(target: string): boolean {
    return target.startsWith('src/')
}

function describeEdge(edge: TEdge): string {
    return edge.target === edge.specifier
        ? `${edge.file} → ${edge.specifier}`
        : `${edge.file} → ${edge.specifier} [${edge.target}]`
}

function violations(list: readonly TEdge[], condition: (edge: TEdge) => boolean): string[] {
    return list.filter(condition).map(describeEdge)
}

function offenders(condition: (edge: TEdge) => boolean): string[] {
    return violations(edges, condition)
}

function isComponentUpwardEdge(edge: TEdge): boolean {
    return (
        under(edge.file, 'components') &&
        (['src/data', 'src/routes', 'src/api'].some((prefix) => isPrefix(edge.target, prefix)) ||
            edge.target === 'vue-router' ||
            edge.target.startsWith('vue-router/'))
    )
}

/** The folder a module sits in under a layer root; `undefined` for a module flat at that root. */
function folderAfter(path: string, prefix: string): string | undefined {
    if (!path.startsWith(prefix)) return undefined
    const rest = path.slice(prefix.length)
    const slash = rest.indexOf('/')
    if (slash === -1) return undefined
    return rest.slice(0, slash)
}

/** Lower-level domains every other domain and data module may depend on. */
const SUPPORTING_DOMAINS = new Set(['suites'])

function isSiblingJump(edge: TEdge): boolean {
    const dataFolder = /^data\/([^/]+)\//.exec(edge.file)?.[1]
    if (dataFolder !== undefined) {
        const target = /^src\/data\/([^/]+)/.exec(edge.target)?.[1]
        return target !== undefined && target !== dataFolder
    }
    if (!under(edge.file, 'domain')) return false
    const domainFolder = folderAfter(edge.file, 'domain/')
    const targetFolder = folderAfter(edge.target, 'src/domain/')
    if (targetFolder === undefined || targetFolder === 'shared' || SUPPORTING_DOMAINS.has(targetFolder)) return false
    return targetFolder !== domainFolder
}

function isDomainLayerEdge(edge: TEdge): boolean {
    if (!under(edge.file, 'domain')) return false
    if (
        isPrefix(edge.target, 'src/lib') ||
        isPrefix(edge.target, 'src/domain/shared') ||
        isPrefix(edge.target, 'src/domain/suites')
    )
        return false
    const ownFolder = folderAfter(edge.file, 'domain/')
    return ownFolder === undefined || !isPrefix(edge.target, `src/domain/${ownFolder}`)
}

function isDataLayerEdge(edge: TEdge): boolean {
    if (!under(edge.file, 'data')) return false
    if (isPrefix(edge.target, 'src/api/generated')) return false
    if (
        isPrefix(edge.target, 'src/lib') ||
        isPrefix(edge.target, 'src/domain/shared') ||
        isPrefix(edge.target, 'src/domain/suites')
    )
        return false
    // Bare package imports are external, not an upward edge inside our trees.
    if (!isInternal(edge.target)) return false
    const folder = folderAfter(edge.file, 'data/')
    if (folder === undefined) return true
    return !isPrefix(edge.target, `src/data/${folder}`) && !isPrefix(edge.target, `src/domain/${folder}`)
}

describe('architecture rules', () => {
    it('rule 1 — @/api/generated is imported only under data/** and by api/client.ts', () => {
        const found = offenders(
            (edge) =>
                isPrefix(edge.target, 'src/api/generated') &&
                !under(edge.file, 'data') &&
                edge.file !== 'api/client.ts',
        )
        expect(found).toEqual([])
    })

    it('rule 2 — the library layer never imports business layers', () => {
        const library = (path: string) =>
            under(path, 'lib') || under(path, 'components/ui') || under(path, 'components/shared')
        const forbidden = ['src/domain', 'src/data', 'src/components/domain', 'src/routes']
        const found = offenders(
            (edge) => library(edge.file) && forbidden.some((prefix) => isPrefix(edge.target, prefix)),
        )
        expect(found).toEqual([])
    })

    it('rule 3 — components never import transport, routes, API or vue-router', () => {
        expect(offenders(isComponentUpwardEdge)).toEqual([])
    })

    it('rule 4 — components/ui imports only the allow-listed dependencies and its own files', () => {
        const allowed = ['vue', 'reka-ui', 'class-variance-authority', '@vueuse/core', '@lucide/vue', 'src/lib/utils']
        const isAllowed = (target: string) => allowed.includes(target) || isPrefix(target, 'src/components/ui')
        const found = offenders((edge) => under(edge.file, 'components/ui') && !isAllowed(edge.target))
        expect(found).toEqual([])
    })

    it('rule 5 — lib imports nothing of ours except lib/utils.ts building cn from its generated tables', () => {
        const found = offenders(
            (edge) =>
                under(edge.file, 'lib') &&
                ((isInternal(edge.target) && !(edge.file === 'lib/utils.ts' && edge.target === 'src/lib/cn-tables')) ||
                    (isPrefix(edge.target, 'cn') && edge.file !== 'lib/utils.ts')),
        )
        expect(found).toEqual([])
    })

    it('rule 6 — the library and the hand-written primitives stay lexically domain-free', () => {
        const denylist = [
            'vendor',
            'isa',
            'benchmark',
            'suite',
            'spec',
            'observation',
            'aggregate',
            'worker',
            'runCount',
            'higher_better',
            'lower_better',
            'quarter',
            'tdp',
            'configHash',
            'provenance',
            'resultKey',
            'platformModel',
        ]
        const pattern = new RegExp(`\\b(${denylist.join('|')})\\b`, 'i')
        const scanned = files.filter(
            (file) =>
                under(file.path, 'lib') ||
                under(file.path, 'components/shared') ||
                /^components\/ui\/(table|card|badge|skeleton)\//.test(file.path),
        )
        const found = scanned
            .map((file) => ({ path: file.path, match: pattern.exec(file.source) }))
            .filter((hit) => hit.match !== null)
            .map((hit) => `${hit.path}: ${hit.match?.[0]}`)
        expect(found).toEqual([])
    })

    it('rule 7 — vue-router lives only in main.ts, App.vue and routes/**, @/routes only in main.ts', () => {
        const routerAllowed = (path: string) => path === 'main.ts' || path === 'App.vue' || under(path, 'routes')
        const routerEdges = offenders(
            (edge) =>
                (edge.target === 'vue-router' || edge.target.startsWith('vue-router/')) && !routerAllowed(edge.file),
        )
        const routerModuleEdges = offenders(
            (edge) => (edge.target === 'src/routes' || edge.target === 'src/routes/index') && edge.file !== 'main.ts',
        )
        expect({ routerEdges, routerModuleEdges }).toEqual({ routerEdges: [], routerModuleEdges: [] })
    })

    it('rule 8 — setConfig appears only in api/client.ts', () => {
        const found = files
            .filter((file) => /\bsetConfig\b/.test(file.source) && file.path !== 'api/client.ts')
            .map((file) => file.path)
        expect(found).toEqual([])
    })

    it('rule 9 — data/ and domain/ stay grouped, import only downward layers, and domain/shared imports only lib and itself', () => {
        const siblingEdges = offenders(isSiblingJump)

        const sharedEdges = offenders(
            (edge) =>
                under(edge.file, 'domain/shared') &&
                !(isPrefix(edge.target, 'src/lib') || isPrefix(edge.target, 'src/domain/shared')),
        )

        const domainLayerEdges = offenders(isDomainLayerEdge)

        const dataLayerEdges = offenders(isDataLayerEdge)

        expect({ siblingEdges, sharedEdges, domainLayerEdges, dataLayerEdges }).toEqual({
            siblingEdges: [],
            sharedEdges: [],
            domainLayerEdges: [],
            dataLayerEdges: [],
        })
    })

    it('normalises relative specifiers before applying the rules', () => {
        const synthetic: TEdge[] = [
            {
                file: 'components/domain/Leaky.vue',
                specifier: '../../data/collections/use-page',
                target: normalizeSpecifier('components/domain/Leaky.vue', '../../data/collections/use-page'),
            },
            {
                file: 'components/domain/Neighbour.vue',
                specifier: './NeighbourRow.vue',
                target: normalizeSpecifier('components/domain/Neighbour.vue', './NeighbourRow.vue'),
            },
        ]

        expect(synthetic.map((edge) => edge.target)).toEqual([
            'src/data/collections/use-page',
            'src/components/domain/NeighbourRow.vue',
        ])
        expect(violations(synthetic, isComponentUpwardEdge)).toEqual([
            'components/domain/Leaky.vue → ../../data/collections/use-page [src/data/collections/use-page]',
        ])
    })

    it('flags a flat domain module importing another domain folder', () => {
        const synthetic: TEdge[] = [
            {
                file: 'domain/flat.ts',
                specifier: '@/domain/collections/models',
                target: normalizeSpecifier('domain/flat.ts', '@/domain/collections/models'),
            },
            {
                file: 'domain/flat.ts',
                specifier: '@/domain/shared/blocks',
                target: normalizeSpecifier('domain/flat.ts', '@/domain/shared/blocks'),
            },
        ]

        expect(violations(synthetic, isSiblingJump)).toEqual([
            'domain/flat.ts → @/domain/collections/models [src/domain/collections/models]',
        ])
        expect(violations(synthetic, isDomainLayerEdge)).toEqual([
            'domain/flat.ts → @/domain/collections/models [src/domain/collections/models]',
        ])
    })

    it('allows data/<domain> to reach domain/shared, domain/suites and its own domain folder', () => {
        const synthetic: TEdge[] = [
            {
                file: 'data/collections/endpoints/endpoints.ts',
                specifier: '@/domain/suites/suites',
                target: normalizeSpecifier('data/collections/endpoints/endpoints.ts', '@/domain/suites/suites'),
            },
            {
                file: 'data/collections/endpoints/endpoints.ts',
                specifier: '@/domain/collections/models',
                target: normalizeSpecifier('data/collections/endpoints/endpoints.ts', '@/domain/collections/models'),
            },
            {
                file: 'data/collections/endpoints/endpoints.ts',
                specifier: '@/domain/other/models',
                target: normalizeSpecifier('data/collections/endpoints/endpoints.ts', '@/domain/other/models'),
            },
        ]

        expect(violations(synthetic, isDataLayerEdge)).toEqual([
            'data/collections/endpoints/endpoints.ts → @/domain/other/models [src/domain/other/models]',
        ])
    })

    it('allows domains to depend on the suites domain but not the reverse or on sibling domains', () => {
        const synthetic: TEdge[] = [
            {
                file: 'domain/collections/models.ts',
                specifier: '@/domain/suites/suites',
                target: normalizeSpecifier('domain/collections/models.ts', '@/domain/suites/suites'),
            },
            {
                file: 'domain/suites/suites.ts',
                specifier: '@/domain/collections/models',
                target: normalizeSpecifier('domain/suites/suites.ts', '@/domain/collections/models'),
            },
        ]

        expect(violations(synthetic, isSiblingJump)).toEqual([
            'domain/suites/suites.ts → @/domain/collections/models [src/domain/collections/models]',
        ])
        expect(violations(synthetic, isDomainLayerEdge)).toEqual([
            'domain/suites/suites.ts → @/domain/collections/models [src/domain/collections/models]',
        ])
    })

    it('flags a data/<domain> module importing another data/<domain> folder', () => {
        const synthetic: TEdge[] = [
            {
                file: 'data/collections/use-page.ts',
                specifier: '@/data/collections/models',
                target: normalizeSpecifier('data/collections/use-page.ts', '@/data/collections/models'),
            },
            {
                file: 'data/collections/use-page.ts',
                specifier: '@/data/reports/models',
                target: normalizeSpecifier('data/collections/use-page.ts', '@/data/reports/models'),
            },
        ]

        expect(violations(synthetic, isSiblingJump)).toEqual([
            'data/collections/use-page.ts → @/data/reports/models [src/data/reports/models]',
        ])
    })
})

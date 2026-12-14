#!/usr/bin/env node
// Regenerate the API client into a temp dir and compare it with src/api,
// so the gate does not depend on git state.
import { spawn } from 'node:child_process'
import { mkdtemp, readdir, readFile, rm } from 'node:fs/promises'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const webDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..')
const expectedRelativeDir = path.join('src', 'api', 'generated')
const expectedDir = path.join(webDir, expectedRelativeDir)

function run(command, args, options) {
    return new Promise((resolve) => {
        const child = spawn(command, args, options)
        child.on('error', (error) => {
            console.error(error)
            resolve(1)
        })
        child.on('close', (code) => resolve(code ?? 1))
    })
}

async function listFiles(dir, prefix = '') {
    const entries = await readdir(path.join(dir, prefix), { withFileTypes: true })
    const files = []
    for (const entry of entries) {
        const relative = path.join(prefix, entry.name)
        if (entry.isDirectory()) {
            files.push(...(await listFiles(dir, relative)))
        } else {
            files.push(relative)
        }
    }
    return files.sort()
}

const tmpDir = await mkdtemp(path.join(os.tmpdir(), 'benchcollect-api-'))
let exitCode = 0

try {
    const tmpApiDir = path.join(tmpDir, 'api')
    const genCode = await run('npx', ['openapi-ts', '-f', 'openapi-ts.config.ts', '-o', tmpApiDir, '-s'], {
        cwd: webDir,
        stdio: 'inherit',
    })

    if (genCode !== 0) {
        exitCode = genCode
    } else {
        const [expectedFiles, actualFiles] = await Promise.all([listFiles(expectedDir), listFiles(tmpApiDir)])

        const expectedSet = new Set(expectedFiles)
        const actualSet = new Set(actualFiles)
        const problems = []

        for (const file of expectedFiles) {
            if (!actualSet.has(file)) {
                problems.push(`missing: ${path.join(expectedRelativeDir, file)}`)
                continue
            }
            const [expected, actual] = await Promise.all([
                readFile(path.join(expectedDir, file)),
                readFile(path.join(tmpApiDir, file)),
            ])
            if (!expected.equals(actual)) {
                problems.push(`differs: ${path.join(expectedRelativeDir, file)}`)
            }
        }
        for (const file of actualFiles) {
            if (!expectedSet.has(file)) {
                problems.push(`extra: ${path.join(expectedRelativeDir, file)}`)
            }
        }

        if (problems.length > 0) {
            for (const problem of problems) {
                console.error(problem)
            }
            exitCode = 1
        } else {
            console.log('api:check ok')
        }
    }
} finally {
    await rm(tmpDir, { recursive: true, force: true })
}

process.exit(exitCode)

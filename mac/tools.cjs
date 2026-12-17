'use strict'

const fs = require('node:fs/promises')
const {createReadStream, createWriteStream} = require('node:fs')
const {createHash} = require('node:crypto')
const {join, resolve} = require('node:path')
const {pipeline} = require('node:stream/promises')
const {createGunzip} = require('node:zlib')
const execFile = require('node:util').promisify(require('node:child_process').execFile)

// Release pins are part of the app. Check the downloaded archive before unpacking
// and the extracted program before installing it or reusing it on a later launch.
const ff = 'https://github.com/eugeneware/ffmpeg-static/releases/download/b6.1.1/'
const deno = 'https://github.com/denoland/deno/releases/download/v2.9.8/'
const manifests = {
  arm64: [
    ['ffmpeg', ff+'ffmpeg-darwin-arm64.gz', 19246198,
      '8923876afa8db5585022d7860ec7e589af192f441c56793971276d450ed3bbfa',
      'a90e3db6a3fd35f6074b013f948b1aa45b31c6375489d39e572bea3f18336584'],
    ['ffprobe', ff+'ffprobe-darwin-arm64.gz', 19207077,
      'd986a8ec7b030899fe66a8a288ed809a3543338705a3ce178cfb85869c5d80be',
      'bb2db6f5d8cef919da12fbf592119a987202a8c060a886f3cab091f9cab90b64'],
    ['deno', deno+'deno-aarch64-apple-darwin.zip', 38770795,
      '9f0bf660393da2eaff044cdc7444cb08c73f235849b61d224d825a194ce7c98e',
      'd1e99265e5e6ee096c5780d88ff7d3e6cfdf33b1953a118b4889cab8ca6980ba']
  ],
  x64: [
    ['ffmpeg', ff+'ffmpeg-darwin-x64.gz', 25296431,
      '929b375c1182d956c51f7ac25e0b2b0411fb01f6f407aa15c9758efeb4242106',
      'ebdddc936f61e14049a2d4b549a412b8a40deeff6540e58a9f2a2da9e6b18894'],
    ['ffprobe', ff+'ffprobe-darwin-x64.gz', 25239438,
      'd4da574d6e2e197bd259b47d69cf262df9e312af24ad960444f6d806d3d4c186',
      'fa3add0ce901f7241abe0dfc0155d958fc834aca3f8ce61f87cc712ae669c1e0'],
    ['deno', deno+'deno-x86_64-apple-darwin.zip', 42797031,
      '4b2f5edd2639b7470f034238b321d7002d8dfb4726d8558f52c17afac370eb2c',
      '5d206ba69742549cc161db06e86f1d93c5622e1dbc8ba9d15a618e538fbc92f4']
  ]
}
const yt = ['yt-dlp', 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp_macos',
  37929376, '1f5896e8d8f6a29c97ce1b9831923284cbe852d086a52b9d7286065e5bbed619']

async function verified(file, expected, signal) {
  try {
    if (!(await fs.lstat(file)).isFile()) return false
    const hash = createHash('sha256')
    for await (const chunk of createReadStream(file, {signal})) hash.update(chunk)
    return hash.digest('hex') === expected
  } catch (error) {
    if (error.code === 'ENOENT') return false
    throw error
  }
}

async function install(directory, spec, signal, report) {
  const [name, url, size, digest, executableDigest] = spec
  const target = join(directory, name)
  if (await verified(target, executableDigest || digest, signal)) {
    await fs.chmod(target, 0o755)
    return target
  }
  const work = await fs.mkdtemp(join(directory, '.install-'))
  const archive = join(work, 'download')
  const program = executableDigest ? join(work, name) : archive
  try {
    const request = AbortSignal.any([signal, AbortSignal.timeout(10 * 60 * 1000)])
    const response = await fetch(url, {signal: request, headers: {'Accept-Encoding':'identity'}})
    if (!response.ok || !response.body) {
      await response.body?.cancel()
      throw new Error('Could not download ' + name + ' (HTTP ' + response.status + '). Try again later.')
    }
    const hash = createHash('sha256')
    let count = 0
    const failure = 'Could not verify ' + name + '. Please retry setup.'
    async function* chunks() {
      for await (const chunk of response.body) {
        count += chunk.length
        if (count > size) throw new Error(failure)
        hash.update(chunk)
        report(count)
        yield chunk
      }
    }
    await fs.writeFile(archive, chunks(), {flag:'wx', mode:0o600, signal:request})
    if (count !== size || hash.digest('hex') !== digest) throw new Error(failure)
    signal.throwIfAborted()
    if (url.endsWith('.gz')) {
      await pipeline(createReadStream(archive), createGunzip(),
        createWriteStream(program, {flags:'wx', mode:0o600}), {signal})
    } else if (url.endsWith('.zip')) {
      await execFile('/usr/bin/unzip', ['-q', archive, name, '-d', work], {signal})
    }
    if (executableDigest && !await verified(program, executableDigest, signal)) throw new Error(failure)
    signal.throwIfAborted()
    await fs.chmod(program, 0o755)
    await fs.rename(program, target)
    return target
  } catch (error) {
    signal.throwIfAborted()
    if (error.code === 'ENOSPC') throw new Error('Free up space on this Mac and retry setup.')
    if (error.name === 'TimeoutError' || error.message === 'fetch failed' || error.message === 'terminated')
      throw new Error('Could not download ' + name + '. Check your connection to GitHub and retry.')
    throw error
  } finally {
    await fs.rm(work, {recursive:true, force:true})
  }
}

async function ensureTools(directory, {progress=()=>{}, signal=new AbortController().signal}={}) {
  if (!manifests[process.arch]) throw new Error('Dropwave requires an Intel or Apple silicon Mac.')
  signal.throwIfAborted()
  const specs = [yt, ...manifests[process.arch]]
  const total = specs.reduce((sum, item) => sum + item[2], 0)
  const tools = {}
  let done = 0, last = -1
  directory = resolve(directory)
  await fs.mkdir(directory, {recursive:true, mode:0o700})
  for (const spec of specs) {
    signal.throwIfAborted()
    const [name, , size] = spec
    const report = bytes => {
      const percent = Math.min(99, Math.floor((done + bytes) * 100 / total))
      if (bytes === 0 || percent !== last) {
        progress({stage:'Preparing tools', percent, detail:name})
        last = percent
      }
    }
    report(0)
    tools[name === 'yt-dlp' ? 'yt' : name] = await install(directory, spec, signal, report)
    done += size
  }
  progress({stage:'Tools ready', percent:100, detail:''})
  return tools
}

module.exports = {ensureTools}

if (require.main === module) {
  async function check() {
    if (process.platform !== 'darwin') throw new Error('Run this check on macOS.')
    const directory = process.argv[2] || join(__dirname, '..', 'tools')
    const tools = await ensureTools(directory)
    for (const [key, file] of Object.entries(tools)) {
      const args = key.startsWith('ff') ? ['-version'] : ['--version']
      const {stdout} = await execFile(file, args, {timeout:60000, env:{...process.env, DENO_NO_UPDATE_CHECK:'1'}})
      const version = stdout.split(/\r?\n/)[0].trim()
      const expected = {yt:/^2026\.12\.12$/, ffmpeg:/^ffmpeg version /, ffprobe:/^ffprobe version /, deno:/^deno 2\.9\.8\b/}
      if (!expected[key].test(version)) throw new Error('Unexpected ' + key + ' version: ' + version)
      console.log(key, version)
    }
  }
  check().catch(error => {console.error(error); process.exitCode = 1})
}

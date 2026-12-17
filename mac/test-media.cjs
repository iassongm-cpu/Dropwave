'use strict';

// node test-media.cjs /path/to/tools
// Generate the fixture locally. This test never needs a video site or account.
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const { once } = require('node:events');
const fs = require('node:fs/promises');
const http = require('node:http');
const os = require('node:os');
const path = require('node:path');
const { download, probe } = require('./media.cjs');

const root = path.resolve(process.argv[2] || path.join(__dirname, '..', 'tools'));
const exe = name => path.join(root, name + (process.platform === 'win32' ? '.exe' : ''));
const tools = { yt: exe('yt-dlp'), ffmpeg: exe('ffmpeg'), ffprobe: exe('ffprobe'), deno: exe('deno') };
const ffmpeg = (...args) => execFileSync(tools.ffmpeg, ['-nostdin', '-v', 'error', ...args], { windowsHide: true });

async function main() {
  const tmp = await fs.mkdtemp(path.join(os.tmpdir(), 'Dropwave media '));
  const server = http.createServer();
  const controller = new AbortController();
  try {
    // One keyframe at zero, and a white flash at frame 9 marks a non-keyframe cut.
    const source = path.join(tmp, 'clip.mp4');
    ffmpeg('-f', 'lavfi', '-i', 'testsrc2=size=800x480:rate=12:duration=2',
      '-f', 'lavfi', '-i', 'sine=frequency=440:duration=2', '-ac', '2', '-c:v', 'libx264',
      '-preset', 'ultrafast', '-g', '240', '-sc_threshold', '0',
      '-vf', "drawbox=color=white:t=fill:enable='eq(n,9)'", '-pix_fmt', 'yuv420p',
      '-c:a', 'aac', '-b:a', '256k', '-movflags', '+faststart', source);
    const clip = await fs.readFile(source);
    server.on('request', (req, res) => {
      if (req.url === '/missing') return res.writeHead(404).end();
      if (req.url === '/page') return res.writeHead(200, { 'Content-Type': 'text/html' }).end('<html>No media</html>');
      if (req.url === '/slow.mp4') {
        controller.abort();
        return res.destroy();
      }
      res.writeHead(200, { 'Content-Type': 'video/mp4', 'Content-Length': clip.length });
      res.end(req.method === 'HEAD' ? undefined : clip);
    });
    server.listen(0, '127.0.0.1');
    await once(server, 'listening');
    const base = 'http://127.0.0.1:' + server.address().port;
    const url = base + '/clip.mp4';
    const folder = path.join(tmp, 'Downloads');
    await fs.mkdir(folder);
    const request = { url, folder, format: 'MP3', quality: '320 kbps' };
    await assert.rejects(probe('file:///test', { tools }), /web link/);
    await assert.rejects(probe('https://user:pass@localhost/', { tools }), /web link/);
    await assert.rejects(probe(base + '/missing', { tools }), /find that video/);
    await assert.rejects(probe(base + '/page', { tools }), /No video or song/);
    const meta = await probe(url, { tools });
    assert.ok(Math.abs(meta.duration - 2) < .05, JSON.stringify(meta));
    assert.equal(meta.title, 'clip');
    console.log('Passed URL checks and duration lookup');

    const cases = [
      ['MP3', '320 kbps', 'mp3'],
      ['WAV', 'Best', 'pcm_s16le', null, .75],
      ['M4A', '192 kbps', 'aac'],
      ['FLAC', 'Best', 'flac'],
      ['Opus', '128 kbps', 'opus'],
      ['MP4', '360p', 'aac', 'h264', .75, 1.75],
      ['MKV', 'Best', 'aac', 'h264'],
      ['WebM', 'Best', 'opus', 'vp9'],
      ['MP3', '320 kbps', 'mp3'],
      ['MP3', '320 kbps', 'mp3', null, .75, 1.75]
    ];
    let original;
    for (const [format, quality, audio, video, start, end] of cases) {
      const updates = [];
      const result = await download({ url, folder, format, quality, start, end },
        { tools, progress: update => updates.push(update) });
      const info = JSON.parse(execFileSync(tools.ffprobe, ['-v', 'error', '-show_streams', '-show_format', '-of', 'json', result]));
      const a = info.streams.find(stream => stream.codec_type === 'audio');
      const v = info.streams.find(stream => stream.codec_type === 'video');
      assert.equal(path.dirname(result), await fs.realpath(folder));
      assert.equal(path.extname(result), '.' + format.toLowerCase());
      assert.equal(a.codec_name, audio);
      assert.equal(v?.codec_name, video || undefined);
      if (video) assert.equal(v.height, quality === '360p' ? 360 : 480);
      const length = (end ?? 2) - (start ?? 0);
      assert.ok(Math.abs(Number(info.format.duration) - length) < .09, info.format.duration);
      assert.equal(updates.at(-1).stage, 'Saving file');
      assert.ok(updates.every(({ percent }) => percent === -1 || (percent >= 0 && percent <= 100)));
      assert.ok(updates.some(({ percent }) => percent > 0));
      if (format === 'MP3') {
        assert.equal(+a.bit_rate, 320000);
        if (!original) original = result;
        else {
          assert.notEqual(result, original);
          if (!start) assert.match(path.basename(result), / \(2\)\.mp3$/);
        }
      }
      if (video && start) {
        const pixel = ffmpeg('-i', result, '-an', '-frames:v', '1', '-vf', 'scale=1:1,format=gray', '-f', 'rawvideo', 'pipe:1');
        assert.ok(pixel[0] > 230, 'Expected the clip to start on the white flash');
      }
      console.log('Passed', path.basename(result));
    }
    await assert.rejects(download({ ...request, format: '../../bad' }, { tools }), /format/);
    await assert.rejects(download({ ...request, quality: 'wrong' }, { tools }), /quality/);
    await assert.rejects(download({ ...request, start: -1 }, { tools }), /start time/);
    await assert.rejects(download({ ...request, start: 1, end: 1 }, { tools }), /end time/);
    await assert.rejects(download({ ...request, start: 3 }, { tools }), /Start time/);
    await assert.rejects(download({ ...request, end: 3 }, { tools }), /End time/);
    await assert.rejects(download({ ...request, url: base + '/slow.mp4' },
      { tools, signal: controller.signal }), { name: 'AbortError' });
    assert.equal((await fs.readdir(folder)).length, cases.length);
    console.log('Passed invalid ranges, cancellation and cleanup');
  } finally {
    server.close();
    server.closeAllConnections();
    await fs.rm(tmp, { recursive: true, force: true, maxRetries: 5 });
  }
}

main().catch(error => { console.error(error); process.exitCode = 1; });

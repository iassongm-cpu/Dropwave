'use strict';

// Main process only. External tools receive argument arrays and no shell input.
const { spawn } = require('node:child_process');
const fs = require('node:fs/promises');
const path = require('node:path');
const { createInterface } = require('node:readline');

const badLink = 'That doesn’t look like a web link. Copy the full address from your browser.';
const single = 'That’s a playlist. Open one video and paste its link instead.';
const noMedia = 'No video or song found here. Copy the link from the player’s Share button.';
const live = 'This stream is live. Try again when the recording is available.';
const noSpace = 'The drive is full. Free up space or choose another drive.';
const noAccess = 'Dropwave can’t save here. Choose a folder you can write to.';
const missingTool = 'A media tool is missing or can’t start. Reinstall Dropwave and try again.';

function cleanLink(input) {
  let text = typeof input === 'string' ? input.trim() : '';
  if (!text) throw Error('Paste a link to the video or song you want to download.');
  if (/[\p{Cc}\s\\]/u.test(text)) throw Error(badLink);
  if (!text.includes('://') && text.split('/')[0].includes('.')) text = 'https://' + text;
  if (!/^https?:\/\/[^/]/i.test(text) || !URL.canParse(text)) throw Error(badLink);
  const { hostname, username, password, pathname, searchParams } = new URL(text);
  if (username || password || (!hostname.includes('.') && !hostname.includes(':') && hostname !== 'localhost'))
    throw Error(badLink);
  if (/(^|\.)youtube\.com$|^(www\.)?youtu\.be$/.test(hostname)) {
    if (/^\/playlist\/?$/.test(pathname)) throw Error(single);
    if (/^\/($|@|channel\/|results)/.test(pathname)) throw Error('Open a video on YouTube, then copy its link from Share.');
    if (/^\/watch\/?$/.test(pathname) && !/^[\w-]{11}$/.test(searchParams.get('v') || ''))
      throw Error('This YouTube link looks incomplete. Copy it again from Share.');
  }
  return text;
}

// Diagnostics may contain user data or text supplied by a site. Never echo them.
function failure(log, downloading) {
  const msg = log.toLowerCase().replace(/https?:\/\/\S+/g, '');
  const status = msg.match(/\bhttp(?: error| status(?: code)?|\/\d(?:\.\d)?)?[: ]+([45]\d\d)\b/)?.[1];
  if (/no space left|disk full|quota exceeded/.test(msg)) return noSpace;
  if (!status && /permission denied|read-only file system|operation not permitted/.test(msg)) return noAccess;
  if (!downloading) {
    if (/empty output|nothing was written|no packets/.test(msg)) return 'There’s no media in that range. Try an earlier start or a longer clip.';
    if (/invalid data|moov atom not found|corrupt/.test(msg)) return 'This file is incomplete or damaged. Try another link.';
    return 'Couldn’t convert this file. Try another format.';
  }
  if (/unsupported url|no video could be found|no media found/.test(msg)) return noMedia;
  if (/incomplete youtube id|invalid url|not a valid url|truncated url/.test(msg)) return badLink;
  if (/private video|video is private/.test(msg)) return 'This video is private. Choose a public video instead.';
  if (/not available in your (country|region)|geo.restricted/.test(msg)) return 'This site restricts playback in your region. Try another video or song.';
  if (/drm.protected|digital rights management/.test(msg)) return 'This media is copy-protected. Choose an unprotected video or song.';
  if (/currently live|is a live stream|live event will begin|premiere will begin/.test(msg)) return live;
  if (status === '429' || /too many requests|rate limit/.test(msg)) return 'This site is limiting requests. Wait a few minutes before trying again.';
  if (/not a bot|captcha|browser check|confirm you/.test(msg)) return 'This site needs a browser check. Try another public link or try again later.';
  if (status === '401' || /sign in|log.?in required|members.only/.test(msg)) return 'This link requires sign-in. Choose a public video or song.';
  if (status === '403') return 'The site blocked this download. Try a different public link or try again later.';
  if (status === '404' || status === '410' || /not found on this server|video not found|has been removed/.test(msg))
    return 'Couldn’t find that video or song. Check the link or copy it again.';
  if (status === '408' || status === '504' || /timed out|timeout/.test(msg))
    return 'The site took too long to respond. Check your connection or try again later.';
  if (status?.startsWith('5')) return 'The site is having trouble. Wait a few minutes and try again.';
  if (/getaddrinfo|resolve host|failed to resolve|name resolution|name or service not known|nodename nor servname/.test(msg))
    return 'Can’t find this site. Check the web address and your internet connection.';
  if (/network is (down|unreachable)|no route to host/.test(msg)) return 'You appear to be offline. Reconnect and try again.';
  if (/certificate.verify.failed|ssl certificate/.test(msg)) return 'Couldn’t verify this site’s security certificate. Check the address and system clock.';
  if (/connection (refused|reset|aborted)|unable to connect/.test(msg)) return 'Couldn’t reach this site. Check your connection or try again later.';
  if (/requested format|no video formats|no formats found/.test(msg)) return 'No matching stream is available. Try another format or link.';
  if (/unavailable|not available/.test(msg)) return 'This video or song is unavailable. Check that it plays publicly or try another.';
  return 'Couldn’t read this link. Check that it plays in a browser and try again.';
}

function run(tool, args, { tools, signal }, cwd, onLine) {
  signal?.throwIfAborted();
  const exe = tools[tool];
  if (!exe || !path.isAbsolute(exe)) throw Error(missingTool);
  return new Promise((resolve, reject) => {
    const group = process.platform !== 'win32';
    const child = spawn(exe, args, {
      cwd, detached: group, windowsHide: true, stdio: ['ignore', 'pipe', 'pipe'],
      env: { ...process.env, PATH: path.dirname(tools.ffmpeg) + path.delimiter + (process.env.PATH || '') }
    });
    // yt-dlp may have an FFmpeg child mid-merge. Kill the whole process group
    // on macOS and wait for the pipes to close before deleting the workspace.
    function abort() {
      if (!child.pid) return;
      try {
        if (group) process.kill(-child.pid, 'SIGKILL');
        else child.kill('SIGKILL');
      } catch (e) {
        if (e.code !== 'ESRCH') child.kill('SIGKILL');
      }
    }
    signal?.addEventListener('abort', abort, { once: true });
    let diagnostic = '', error;
    child.once('error', () => { error = Error(missingTool); });
    child.stderr.setEncoding('utf8').on('data', data => {
      diagnostic = (diagnostic + data).slice(-16384);
    });
    createInterface({ input: child.stdout, crlfDelay: Infinity }).on('line', line => {
      if (error || signal?.aborted) return;
      try { onLine(line); }
      catch {
        error = Error('Couldn’t read the media details. Try a different link.');
        abort();
      }
    });
    child.once('close', code => {
      signal?.removeEventListener('abort', abort);
      if (signal?.aborted) reject(signal.reason);
      else if (error) reject(error);
      else if (code !== 0) reject(Error(failure(diagnostic.split('ERROR:').at(-1), tool === 'yt')));
      else resolve();
    });
  });
}

function common({ tools }) {
  return [
    '--ignore-config', '--no-plugin-dirs', '--no-js-runtimes', '--js-runtimes', 'deno:' + tools.deno,
    '--ffmpeg-location', path.dirname(tools.ffmpeg), '--encoding', 'utf-8', '--color', 'never',
    '--no-playlist', '--playlist-items', '1', '--match-filters', '!is_live & !playlist_index',
    '--print', 'pre_process:DWKIND%(is_live)s|%(playlist_index)s', '--print', 'playlist:DWLIST%(playlist_count)s'
  ];
}

function filterMessage(line) {
  if (/^DWLIST|^DWKIND[^|]*\|\d+/.test(line)) return single;
  if (/^DWKINDtrue\|/i.test(line)) return live;
}

async function probe(input, options) {
  const url = cleanLink(input);
  const args = [...common(options), '--simulate', '--no-check-formats', '--no-warnings',
    '--socket-timeout', '8', '--retries', '0', '--extractor-retries', '0',
    '--print', 'DWINFO%(.{duration,title})j', '--', url];
  let metadata, reason;
  await run('yt', args, options, undefined, line => {
    if (line.startsWith('DWINFO')) metadata = JSON.parse(line.slice(6));
    else reason = filterMessage(line) || reason;
  });
  if (!metadata) throw Error(reason || noMedia);
  let duration = Number(metadata.duration);
  // Direct files sometimes have no page metadata. Restrict this remote probe
  // to HTTP(S) and treat missing duration as a valid, still downloadable link.
  if (!(duration > 0) && /\.(mp4|mkv|webm|mov|m4v|mp3|m4a|wav|opus|ogg|aac|flac)$/i.test(new URL(url).pathname)) {
    try {
      await run('ffprobe', ['-v', 'error', '-protocol_whitelist', 'http,https,tcp,tls,httpproxy',
        '-rw_timeout', '5000000', '-probesize', '1048576', '-analyzeduration', '1000000',
        '-show_entries', 'format=duration', '-of', 'default=nw=1:nk=1', '-i', url],
        options, undefined, line => { duration = Number(line); });
    } catch { options.signal?.throwIfAborted(); }
  }
  return { duration: duration > 0 && Number.isFinite(duration) ? duration : null, title: clean(metadata.title) };
}

function clean(value) {
  return String(value ?? '').replace(/[\p{Cc}\u202a-\u202e\u2066-\u2069]+/gu, ' ').trim().slice(0, 512);
}

function stamp(seconds) {
  const minutes = Math.floor(seconds / 60);
  const pad = n => String(n).padStart(2, '0');
  return (minutes >= 60 ? pad(Math.floor(minutes / 60)) + '-' : '') +
    pad(minutes % 60) + '-' + pad(Math.floor(seconds % 60)) + (seconds % 1).toFixed(6).slice(1).replace(/\.?0+$/, '');
}

function parameters({ url, folder, format, quality = 'Best', start, end }) {
  url = cleanLink(url);
  if (typeof folder !== 'string' || !path.isAbsolute(folder)) throw Error('Choose a save folder.');
  start ??= 0;
  if (!Number.isFinite(start) || start < 0 || start >= 1e11) throw Error('Enter a valid start time of zero or later.');
  start = Number(start.toFixed(6));
  if (end != null) {
    if (!Number.isFinite(end) || end >= 1e11 || +end.toFixed(6) <= start)
      throw Error('Choose an end time after the start, or leave it blank.');
    end = Number(end.toFixed(6));
  }
  const video = ['MP4', 'MKV', 'WebM'].includes(format);
  if (!video && !['MP3', 'M4A', 'FLAC', 'WAV', 'Opus'].includes(format))
    throw Error('Choose an audio or video format.');
  let limit = 0;
  if (quality !== 'Best' && format !== 'FLAC' && format !== 'WAV') {
    const allowed = video ? ['2160p', '1440p', '1080p', '720p', '480p', '360p'] :
      ['128 kbps', '192 kbps', '256 kbps', '320 kbps'];
    if (!allowed.includes(quality)) throw Error('Choose a quality from the list.');
    limit = parseInt(quality, 10);
  }
  return { url, folder, format, video, start, end, limit };
}

async function fetchSource({ url, format, video, limit }, options, cwd, report) {
  const args = [...common(options), '--no-simulate', '--abort-on-error', '--abort-on-unavailable-fragments',
    '--socket-timeout', '25', '--retries', '3', '--fragment-retries', '3', '--progress',
    '--newline', '--progress-delta', '0.2', '--progress-template',
    'download:DWPROG%(progress._percent)s|%(progress.downloaded_bytes)s|%(progress.speed)s|%(info.vcodec)s|%(info.acodec)s',
    '--print', 'before_dl:DWMETA%(.{title,track,artist,album,uploader,creator,release_year})j',
    '--print', 'after_move:DWPATH%(filepath)j', '--output', 'source.%(ext)s',
    '--format', video ? 'bv*+ba/b/bv' : 'ba/b', '--merge-output-format', 'mkv'];
  if (video) {
    const preference = format === 'MP4' ? ',hdr:sdr,vcodec:h264,acodec:mp4a' : format === 'WebM' ? ',vcodec:vp9,acodec:opus' : '';
    args.push('--format-sort', 'lang,res' + (limit ? ':' + limit : '') + ',fps' + preference);
  }
  args.push('--', url);
  let source, reason, tags = {};
  await run('yt', args, options, cwd, line => {
    if (line.startsWith('DWPATH')) source = JSON.parse(line.slice(6));
    else if (line.startsWith('DWMETA')) {
      tags = JSON.parse(line.slice(6));
      report('Downloading');
    } else if (line.startsWith('DWPROG')) {
      const [percent, bytes, speed, v, a] = line.slice(6).split('|');
      const detail = [];
      if (bytes > 0) detail.push((bytes / 1e6).toFixed(1) + ' MB');
      if (speed > 0) detail.push((speed / 1e6).toFixed(1) + ' MB/s');
      report(v === 'none' ? 'Downloading audio' : a === 'none' ? 'Downloading video' : 'Downloading',
        Number(percent), detail.join(' · '));
    } else reason = filterMessage(line) || reason;
  });
  if (!source) throw Error(reason || noMedia);
  const input = path.resolve(cwd, source);
  if (path.dirname(input) !== cwd || !/^source\.[a-z0-9]+$/i.test(path.basename(input)) || !(await fs.lstat(input)).isFile())
    throw Error('The download didn’t finish. Please try again.');
  return { input, tags };
}

async function convert(params, options, cwd, report) {
  const { video, format, limit, start, end } = params;
  const { input, tags } = await fetchSource(params, options, cwd, report);
  report('Preparing file');
  let json = '';
  await run('ffprobe', ['-v', 'error', '-protocol_whitelist', 'file,pipe', '-show_entries',
    'stream=index,codec_type,codec_name,width,height,channels,sample_rate,pix_fmt:stream_disposition=attached_pic:format=duration:format_tags=title,artist,album,date',
    '-of', 'json', '-i', input], options, cwd, line => { json += line; });
  const media = JSON.parse(json);
  const v = media.streams.find(s => s.codec_type === 'video' && !s.disposition?.attached_pic);
  const a = media.streams.find(s => s.codec_type === 'audio');
  if (video && !v) throw Error('This link has audio only. Choose an audio format.');
  if (!video && !a) throw Error('This video doesn’t have an audio track.');

  const clip = start > 0 || end != null;
  let duration = Number(media.format?.duration), suffix = '';
  if (clip) {
    if (!(duration > 0 && Number.isFinite(duration))) throw Error('Couldn’t check this file’s length. Try downloading it in full.');
    const last = stamp(+duration.toFixed(3)).replaceAll('-', ':');
    if (start >= duration) throw Error('Start time must be before ' + last + ', the end of this file.');
    // Sites may round up to whole seconds. Accept that displayed end only.
    if (end > duration && end !== Math.ceil(duration))
      throw Error('End time is past ' + last + '. Choose an earlier time or leave it blank.');
    const toEnd = end == null || end > duration;
    suffix = ' [' + stamp(start) + ' to ' + (toEnd ? 'end' : stamp(end)) + ']';
    duration = (toEnd ? duration : end) - start;
  }

  const output = path.join(cwd, 'result.' + format.toLowerCase());
  const args = ['-nostdin', '-n', '-hide_banner', '-loglevel', 'error', '-xerror', '-abort_on',
    clip ? 'empty_output+empty_output_stream' : 'empty_output', '-nostats', '-progress', 'pipe:1', '-protocol_whitelist', 'file,pipe'];
  // Seek before input, then re-encode clips for accurate non-keyframe cuts.
  if (start) args.push('-ss', start.toFixed(6), '-accurate_seek');
  args.push('-i', input, '-map_metadata', '-1');
  if (clip) args.push('-t', duration.toFixed(6), '-map_chapters', '-1');
  if (video) args.push('-map', '0:' + v.index);
  if (a) args.push('-map', '0:' + a.index);
  let encoding = false;
  if (video) {
    const resize = limit && Math.min(v.width, v.height) > limit;
    const compatible = format === 'MKV' || (format === 'MP4' ?
      v.codec_name === 'h264' && v.pix_fmt === 'yuv420p' : ['vp9', 'av1', 'vp8'].includes(v.codec_name));
    if (!clip && compatible && !resize) args.push('-c:v', 'copy');
    else {
      encoding = true;
      const filter = resize ? 'scale=' + (v.width >= v.height ? '-2:' + limit : limit + ':-2') : 'pad=ceil(iw/2)*2:ceil(ih/2)*2';
      args.push('-vf', filter, '-pix_fmt', 'yuv420p');
      if (format === 'WebM') args.push('-c:v', 'libvpx-vp9', '-crf', '28', '-b:v', '0', '-cpu-used', '4', '-row-mt', '1');
      else args.push('-c:v', 'libx264', '-preset', 'veryfast', '-crf', '18');
    }
  }
  if (a) {
    let codec = { MP3: 'libmp3lame', MP4: 'aac', M4A: 'aac', WebM: 'libopus', Opus: 'libopus',
      FLAC: 'flac', WAV: 'pcm_s16le', MKV: clip ? 'aac' : 'copy' }[format];
    if (!clip && (video || !limit) && codec.replace(/^lib/, '').replace('mp3lame', 'mp3') === a.codec_name) codec = 'copy';
    args.push('-c:a', codec);
    if (codec !== 'copy') encoding = true;
    if (['aac', 'libmp3lame', 'libopus'].includes(codec)) {
      const bitrate = video ? 192 : limit || 320;
      args.push('-b:a', bitrate + 'k');
      if (a.channels > 2 || (a.channels === 1 && bitrate > 256 && codec !== 'libmp3lame')) args.push('-ac', '2');
      if (a.sample_rate < 32000 || a.sample_rate > 48000) args.push('-ar', '48000');
    }
  }
  if (format === 'M4A' || format === 'MP4') args.push('-movflags', '+faststart');
  if (format === 'WAV') args.push('-rf64', 'auto');
  const existing = media.format?.tags || {};
  const metadata = {
    title: tags.track || existing.title || tags.title,
    artist: tags.artist || tags.creator || tags.uploader || existing.artist,
    album: tags.album || existing.album,
    date: tags.release_year || existing.date
  };
  for (const [key, value] of Object.entries(metadata)) {
    if (value) args.push('-metadata', key + '=' + clean(value));
  }
  args.push(output);
  const stage = (encoding ? 'Converting to ' : 'Saving ') + format;
  report(stage, duration > 0 ? 0 : -1);
  await run('ffmpeg', args, options, cwd, line => {
    if (duration > 0 && line.startsWith('out_time_us=')) report(stage, Number(line.slice(12)) / 1e4 / duration);
  });
  if (!(await fs.stat(output)).size) throw Error('The converted file was empty. Try another format.');
  report('Saving file');
  return publish(output, params.folder, tags.title, suffix, options.signal);
}

async function publish(output, folder, title, suffix, signal) {
  let name = clean(title).replace(/[<>:"/\\|?*]/g, '-').replace(/^[ .]+|[ .]+$/g, '');
  // Keep room for the timestamp, suffix and extension on 255-byte volumes.
  while (Buffer.byteLength(name) > 175) name = name.slice(0, -1);
  name = (name.replace(/[\uD800-\uDBFF]$/, '') || 'Download') + suffix;
  for (let i = 1; i <= 9999; i++) {
    signal?.throwIfAborted();
    const dest = path.join(folder, name + (i === 1 ? '' : ' (' + i + ')') + path.extname(output));
    try {
      // A hard link publishes atomically without replacing existing files.
      // Fall back to exclusive copy for volumes without hard link support.
      try { await fs.link(output, dest); }
      catch (err) {
        if (!['EPERM', 'ENOTSUP', 'EOPNOTSUPP', 'EXDEV', 'ENOSYS'].includes(err.code)) throw err;
        await fs.copyFile(output, dest, fs.constants.COPYFILE_EXCL);
      }
      return dest;
    } catch (err) {
      if (err.code !== 'EEXIST' && err.code !== 'EISDIR') throw err;
    }
  }
  throw Error('Too many files have this name. Choose a different folder.');
}

async function download(request, options) {
  const params = parameters(request);
  const report = (stage, percent = -1, detail = '') => options.progress?.({
    stage, percent: Number.isFinite(percent) && percent >= 0 ? Math.min(100, percent) : -1, detail
  });
  let cwd;
  try {
    options.signal?.throwIfAborted();
    report('Reading link');
    // Canonicalise /var versus /private/var and symlinked external volumes.
    params.folder = await fs.realpath(params.folder);
    cwd = await fs.mkdtemp(path.join(params.folder, '.dropwave-'));
    return await convert(params, options, cwd, report);
  } catch (err) {
    if (options.signal?.aborted) throw options.signal.reason;
    if (['EACCES', 'EPERM', 'EROFS'].includes(err.code)) throw Error(noAccess);
    if (['ENOSPC', 'EDQUOT'].includes(err.code)) throw Error(noSpace);
    if (['ENOENT', 'ENOTDIR'].includes(err.code)) throw Error('The save folder is unavailable. Choose another folder.');
    if (err.code === 'ENAMETOOLONG') throw Error('The save path is too long. Choose a folder closer to the drive root.');
    throw err;
  } finally {
    if (cwd) await fs.rm(cwd, { recursive: true, force: true, maxRetries: 5 }).catch(() => {});
  }
}

module.exports = { download, probe };

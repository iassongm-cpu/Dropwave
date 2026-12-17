const fs=require('node:fs')
const path=require('node:path')
const {once}=require('node:events')
const assert=require('node:assert/strict')
const wait=ms=>new Promise(r=>setTimeout(r,ms))
const {execFileSync}=require('node:child_process')
let profile,tools
module.exports=async win=>{
  const wc=win.webContents
  wc.setBackgroundThrottling(false)
  const timeout=setTimeout(()=>require('electron').app.exit(2),90000)
  const folder=path.resolve(__dirname,'../build/mac-preview')
  fs.mkdirSync(folder,{recursive:true})
  wc.on('console-message',event=>{if(event.level==='error')console.error(event.message)})
  await once(wc,'did-finish-load')
  const js=code=>wc.executeJavaScript(code)
  const click=id=>js("document.getElementById('"+id+"').click()")
  const show=async name=>{
    await js("Promise.all(Array.from(document.images,i=>i.decode()))")
    if(name==='gallery'||name==='compact-menu'){
      const loaded="Array.from(document.querySelectorAll('#panels canvas'),c=>c.getContext('2d').getImageData(c.width/2,c.height/2,1,1).data[3]).filter(Boolean).length"
      for(let n=0;n<50&&await js(loaded)!==7;n++)await wait(100)
      assert.equal(await js(loaded),7)
    }
    await wait(name==='gallery'?900:180)
    const image=await wc.capturePage()
    fs.writeFileSync(path.join(folder,name+'.png'),image.toPNG())
  }
  await wait(350)
  assert.equal(await js("document.querySelector('#deck').className"),'Ronin wide')
  await show('Ronin')
  await click('skins')
  await show('gallery')
  for(const name of ['Original','Tidal','Plum','Pixie','Vortex','Visor','Ronin']){
    await js("document.querySelector('[data-skin="+name+"]').click()")
    assert.equal(await js("document.getElementById('shell').src.split('/').pop()"),name+'.png')
    await show(name)
    await click('skins')
    if(name==='Original')await show('compact-menu')
  }
  await click('history')
  await click('colors');await show('palette')
  await js("document.querySelector('.swatch').click()")
  await click('video')
  await js("document.querySelector('#length').selectedIndex=1;document.querySelector('#length').onchange()")
  await js("for(let [id,s] of [['start','011508'],['end','011518']]){const e=document.getElementById(id);e.value=s;e.oninput({inputType:'insertText'})}")
  assert.equal(await js("document.getElementById('duration').textContent"),'00:10')
  await show('clip')
  await click('download')
  assert.match(await js("document.getElementById('message').textContent"),/Paste/)
  await js("document.querySelector('#link').value='https://example.org/song';document.querySelector('#end').value='00:01'")
  await click('download')
  assert.match(await js("document.getElementById('message').textContent"),/after/)
  await show('error')
  await click('settings')
  await show('settings')
  await click('history')
  await click('audio')
  const file=path.join(profile,'fixture.wav')
  execFileSync(tools.ffmpeg,['-nostdin','-loglevel','error','-f','lavfi','-i','sine=duration=3',file],{windowsHide:true})
  const wave=fs.readFileSync(file)
  const server=require('node:http').createServer((req,res)=>{
    res.writeHead(200,{'Content-Type':'audio/wav','Content-Length':wave.length})
    res.end(wave)
  })
  server.listen(0,'127.0.0.1')
  await once(server,'listening')
  const url='http://127.0.0.1:'+server.address().port+'/song.wav'
  await js("document.getElementById('start').value='00:01';document.getElementById('end').value='00:02';document.getElementById('link').value='"+url+"';document.getElementById('link').oninput()")
  await click('download')
  for(let n=0;n<240;n++){
    const state=await js("document.getElementById('status').textContent")
    if(state==='SAVED'||state==='CHECK INPUT')break
    await wait(250)
  }
  server.close()
  await show('saved')
  const name=await js("document.getElementById('message').textContent")
  assert.match(name,/\.mp3$/i)
  const seconds=execFileSync(tools.ffprobe,['-v','error','-show_entries','format=duration','-of','csv=p=0',path.join(profile,name)],{windowsHide:true})
  assert(Math.abs(Number(seconds)-1)<.12)
  console.log('Passed download through app UI and verified 1-second clip')
  console.log('Default, all skins, gallery, colours, settings, clip length and errors passed')
  clearTimeout(timeout)
}

module.exports.configure=(setup,directory)=>{
  profile=directory
  const root=process.env.DROPWAVE_TEST_TOOLS || path.resolve(__dirname,'../tools')
  const exe=name=>path.join(root,name+(process.platform==='win32'?'.exe':''))
  tools={yt:exe('yt-dlp'),deno:exe('deno'),ffmpeg:exe('ffmpeg'),ffprobe:exe('ffprobe')}
  profile=path.join(profile,'Downloads')
  fs.mkdirSync(profile)
  require('electron').app.setPath('downloads',profile)
  setup.ensureTools=async(_dir,{progress})=>{
    progress({stage:'Tools ready',percent:100})
    return tools
  }
}

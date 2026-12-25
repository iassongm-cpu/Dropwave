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
  const skins=['Tidal','Plum','Pixie','Vortex','Gundam']
  fs.mkdirSync(folder,{recursive:true})
  wc.on('console-message',event=>{if(event.level==='error'||event.message.includes('Dropwave static mode'))console.error(event.message)})
  await once(wc,'did-finish-load')
  const js=code=>wc.executeJavaScript(code)
  const click=id=>js("document.getElementById('"+id+"').click()")
  const show=async name=>{
    await js("Promise.all(Array.from(document.images,i=>i.decode()))")
    if(skins.includes(name)){
      const loaded="document.getElementById('deck').classList.contains('head-ready')&&document.getElementById('head').width>0"
      for(let n=0;n<40&&!await js(loaded);n++)await wait(100)
      assert(await js(loaded),name+' neutral pose')
      const expected=await js("!matchMedia('(prefers-reduced-motion: reduce)').matches&&!!document.createElement('canvas').getContext('webgl2')")
      if(expected){
        const ready="document.getElementById('deck').classList.contains('mesh-ready')"
        for(let n=0;n<80&&!await js(ready);n++)await wait(100)
        assert(await js(ready),name+' WebGL model')
      }
    }
    if(name==='gallery'||name==='compact-menu'){
      const loaded="Array.from(document.querySelectorAll('#panels canvas'),c=>c.getContext('2d').getImageData(c.width/2,c.height/2,1,1).data[3]).filter(Boolean).length"
      for(let n=0;n<50&&await js(loaded)!==5;n++)await wait(100)
      assert.equal(await js(loaded),5)
    }
    // A hidden Electron window only presents a compositor frame on request.
    await wc.capturePage()
    await wait(name==='gallery'?900:250)
    await wc.capturePage()
    await wait(100)
    let image=await wc.capturePage()
    if(skins.includes(name)){
      // capturePage can return the compositor's previous frame in a hidden window.
      const centerAlpha=()=>{
        const {width,height}=image.getSize()
        return image.toBitmap()[4*(Math.floor(height/2)*width+Math.floor(width/2))+3]
      }
      for(let n=0;n<25&&!centerAlpha();n++){await wait(100);image=await wc.capturePage()}
      assert(centerAlpha()>0,'Model is present in the captured frame')
    }
    fs.writeFileSync(path.join(folder,name+'.png'),image.toPNG())
  }
  await wait(350)
  assert(await js("document.querySelector('#deck').classList.contains('Gundam')"),'Retired preferences open Gundam')
  assert.equal(await js("(async()=> (await window.deck.state()).prefs.skin)()"),'Gundam')
  await show('Gundam')
  await click('skins')
  await show('gallery')
  assert.deepEqual(await js("Array.from(document.querySelectorAll('[data-skin]'),e=>e.dataset.skin)"),['Gundam','Pixie','Vortex','Tidal','Plum'])
  for(const name of skins){
    await js("document.querySelector('[data-skin="+name+"]').click()")
    assert.equal(await js("document.getElementById('shell').src.split('/').slice(-2).join('/')"),(name==='Gundam'?'SoftClub':name)+'/plate.png')
    await show(name)
    if(name!=='Gundam'){
      const compact=['Tidal','Plum'].includes(name)
      const bounds=await js("['audio','video','download'].map(id=>{const e=document.getElementById(id).getBoundingClientRect(),s=document.getElementById('deck');return [Math.round((e.x+e.width/2)*s.offsetWidth/s.getBoundingClientRect().width),Math.round((e.y+e.height/2)*s.offsetHeight/s.getBoundingClientRect().height)]})")
      assert.deepEqual(bounds,compact?[[196,247],[350,247],[368,437]]:[[211,472],[361,472],[1074,472]])
      await click('video')
      await show(name+'-video')
      assert.equal(await js("getComputedStyle(document.getElementById('switch'),'::before').opacity"),'1')
      if(await js("!!document.getElementById('clubMesh')")){
        const [width,height]=win.getContentSize()
        wc.send('pointer',{x:width+190,y:-180})
        const posed=()=>js("getComputedStyle(document.getElementById('clubMesh')).display==='block'&&document.getElementById('deck').classList.contains('tilted')")
        for(let n=0;n<30&&!await posed();n++)await wait(100)
        assert(await posed(),name+' entered tilt mode')
        await wait(400)
        await show(name+'-turn')
        wc.send('pointer',null)
        for(let n=0;n<40&&await posed();n++)await wait(100)
        assert(!await posed(),name+' returned to centre')
      }
      await click('audio')
      if(!compact){
        await click('colors')
        await js("document.querySelector('#clubLights [data-light=\"#da83ff\"]').click()")
        await show(name+'-violet')
        const [width,height]=win.getContentSize()
        const [sx,sy]=name==='Pixie'?[277,168]:[48,251]
        const spot=await wc.capturePage({x:Math.floor(width*sx/1360)-1,y:Math.floor(height*sy/600)-1,width:3,height:3})
        assert(spot.toBitmap().some((blue,i,a)=>i%4===0&&blue>a[i+1]+24),name+' LED tint')
      }
    }
    if(name==='Gundam'){
      if(await js("!!document.getElementById('clubMesh')")){
        const [width,height]=win.getContentSize()
        const pose=()=>js("document.getElementById('surface').style.transform")
        const facing=async pattern=>{
          for(let n=0;n<40&&!pattern.test(await pose());n++)await wait(100)
          assert.match(await pose(),pattern,'Turns towards the pointer outside the window')
        }
        const helm=async()=>(await wc.capturePage({x:Math.floor(width*.44),y:Math.floor(height*.3),width:Math.floor(width*.12),height:Math.floor(height*.46)})).toBitmap()
        const centered=await helm()
        wc.send('pointer',{x:width+190,y:-180})
        await facing(/rotateY\(0\.0907.*rotateX\(0\.0663/)
        assert(!(await helm()).equals(centered),'The model rotates with its controls')
        await show('soft-turn')
        await click('video')
        wc.send('pointer',{x:-190,y:height+180})
        await facing(/rotateY\(-0\.0907.*rotateX\(-0\.0663/)
        await show('soft-turn-video')
        wc.send('pointer',{x:width-1,y:height/2})
        for(let n=0;n<40&&await pose();n++)await wait(100)
        assert.equal(await pose(),'','Any point inside restores the flat front view')
        await click('audio')
        await wait(150)
        assert((await helm()).equals(centered),'Returns to the original front view')
        console.log('Gundam rotation and exact recentering passed')
      }else{
        assert(await js("getComputedStyle(document.getElementById('head')).display==='block'"))
        console.log('Gundam static fallback passed')
      }
    }
    await click('skins')
    if(name==='Gundam')await show('soft-gallery')
    if(name==='Tidal')await show('compact-menu')
  }
  await click('history')
  await click('colors')
  assert.equal(await js("document.querySelectorAll('#clubLights [role=menuitemradio]').length"),6)
  assert.equal(await js("document.querySelector('#clubLights [aria-checked=true]').textContent"),'Seafoam')
  assert(await js("!document.getElementById('form').hidden&&!document.querySelector('#panels input')"))
  assert(await js("['url','outputDock'].every(id=>getComputedStyle(document.getElementById(id)).opacity==='0')"),'No text behind the glass palette')
  await wc.capturePage()
  await js("Promise.all(document.getElementById('clubLights').getAnimations().map(a=>a.finished))")
  await show('palette')
  await js("document.querySelector('#clubLights [data-light=\"#ff6694\"]').click()")
  assert(await js("document.getElementById('clubLights').inert"))
  await wc.capturePage()
  await show('soft-rose')
  // Sample the actual render in both motion and reduced-motion runs. The
  // central lamp, eye, couplers and wing trim are outside the HTML overlay.
  const [width,height]=win.getContentSize()
  for(const [x,y] of [[680,210],[620,392],[490,355],[869,356],[268,184],[1076,185]]){
    const spot=await wc.capturePage({x:Math.floor(width*x/1360)-2,y:Math.floor(height*y/600)-2,width:5,height:5})
    const bgra=spot.toBitmap()
    assert(bgra.some((red,i)=>i%4===2&&red>bgra[i-1]+45),'Rose light at '+x+', '+y)
  }
  await click('colors')
  assert.equal(await js("document.querySelector('#clubLights [aria-checked=true]').textContent"),'Rose')
  await js("document.querySelector('#clubLights [aria-checked=true]').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',bubbles:true}))")
  assert(await js("document.getElementById('clubLights').inert"))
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
  fs.writeFileSync(path.join(directory,'settings.json'),JSON.stringify({skin:'Ronin',colors:{SoftClub:'#99fbe4'}}))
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

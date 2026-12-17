'use strict'
const $=id=>document.getElementById(id), api=window.deck
const defaults={Original:'#b3ff00',Tidal:'#29daff',Plum:'#b3ff00',Ronin:'#49ffcf',Visor:'#49ffcf',Pixie:'#c6d79a',Vortex:'#ff4519'}
const labels={Ronin:'Ronin V3',Visor:'Ronin V2'}
const presets={Lime:'#b3ff00',Seafoam:'#49ffcf',Ice:'#29daff',Violet:'#da83ff',Rose:'#ff6694',Amber:'#ff851b'}
const formats={audio:['MP3','M4A','WAV','FLAC','Opus'],video:['MP4','MKV','WebM']}
let p,skin,wide,busy=false,page='',duration=null,lookupTimer,seq=0,frame=0,until=0,ready=false
const form=$('form'), deckEl=$('deck'), link=$('link'), start=$('start'),end=$('end'), fmt=$('format'), quality=$('quality')
const save=()=>api.save(p)
const mode=()=>p.video?'video':'audio'
const clip=()=>$('length').selectedIndex===1
function scale(){
  deckEl.style.transform='scale('+Math.min(innerWidth/deckEl.offsetWidth,innerHeight/deckEl.offsetHeight)+')'
}
window.onresize=scale
function palette(value){
  const c=/^#[0-9a-f]{6}$/i.test(value)?value:defaults[skin]
  const [r,g,b]=c.slice(1).match(/../g).map(x=>parseInt(x,16))
  const lum=.213*r+.715*g+.072*b
  deckEl.style.setProperty('--accent',c)
  deckEl.style.setProperty('--ink',lum<94?'#fff':'#101719')
  deckEl.style.setProperty('--light','color-mix(in srgb,'+c+',white '+(lum<120?'65':'20')+'%)')
  draw()
}
function apply(name){
  skin=p.skin=Object.hasOwn(defaults,name)?name:'Ronin'
  wide=['Pixie','Ronin','Visor','Vortex'].includes(skin)
  $('shell').src='assets/'+skin+'.png'
  deckEl.className=skin+(wide?' wide':'')
  $('display').title=skin==='Pixie'?'Play with Pixie':'Switch visualiser'
  link.placeholder=wide?'Paste a media link':'Paste a YouTube or other media link'
  palette(p.colors[skin])
  deckEl.hidden=false
  refresh()
  scale()
  api.fit(wide).then(scale)
}
function options(node,list,saved){
  node.replaceChildren(...list.map(v=>new Option(v==='Best'?'Best available':v,v)))
  node.value=list.includes(saved)?saved:list[0]
}
function setMode(video){
  p.video=video
  $('audio').classList.toggle('active',!video)
  $('video').classList.toggle('active',video)
  options(fmt,formats[mode()],p.formats[mode()])
  setQuality()
}
function setQuality(){
  p.formats[mode()]=fmt.value
  const lossless=['WAV','FLAC'].includes(fmt.value)
  const rates=p.video?['Best','2160p','1440p','1080p','720p','480p','360p']:['320 kbps','256 kbps','192 kbps','128 kbps']
  options(quality,lossless?['Best']:rates,p.quality[fmt.value])
  quality.disabled=lossless
  refresh()
}
function refresh(){
  deckEl.classList.toggle('clip',clip())
  $('readout').textContent=fmt.value.toUpperCase()
  $('bitrate').textContent=quality.value.toUpperCase()
  $('mode').textContent=mode().toUpperCase()
  $('download').textContent='DOWNLOAD '+fmt.value.toUpperCase()+(clip()?' CLIP':'')
  updateTime()
}
function folder(path){
  $('folder').textContent=wide?path.split(/[\\/]/).pop()||path:path
  $('folder').title=path
  $('folder').dataset.path=path
}
function stamp(value){
  const n=Math.floor(value), pad=x=>String(x).padStart(2,'0')
  return (n>=3600?pad(Math.floor(n/3600))+':':'')+pad(Math.floor(n/60)%60)+':'+pad(n%60)
}
function read(node){
  const s=node.value.trim().replace(',','.')
  if(!s)return null
  const key=node===start?'start':'end'
  if(!/^(?:\d{1,3}:)?(?:\d{1,2}:)?\d{1,2}(?:\.\d{1,3})?$/.test(s)|| (s.includes(':')&&!/^\d{1,3}:\d\d(:\d\d)?(\.\d{1,3})?$/.test(s)))
    throw Error('Enter the '+key+' time as 01:15 or 01:02:03. Colons are added for you.')
  const a=s.split(':').map(Number)
  if(a.at(-1)>=60||a.at(-2)>=60) throw Error('Keep minutes and seconds below 60. Try 01:02:03.')
  return a.reduce((sum,v)=>sum*60+v,0)
}
function range(){
  if(!clip())return {start:0,end:null}
  const a=read(start)||0,b=read(end)
  if(b!==null&&b<=a)throw Error('Choose an end time after the start time.')
  if(duration && a>=duration)throw Error('Start before '+stamp(Math.ceil(duration))+', the end of the video.')
  if(duration && b>Math.ceil(duration))throw Error('The video ends at '+stamp(Math.ceil(duration))+'. Set an earlier end time.')
  return {start:a,end:b}
}
function updateTime(){
  start.placeholder=duration>=3600?'00:00:00':'00:00'
  end.placeholder=duration?stamp(Math.ceil(duration)):'--:--'
  $('duration').textContent=''
  if(!clip())return
  try {
    const a=range(),d=(a.end??duration)-a.start
    if(d>0)$('duration').textContent=stamp(d)
  }catch{}
}
function element(parent,tag,text,action){
  const e=document.createElement(tag)
  if(text)e.textContent=text
  if(action)e.onclick=action
  parent.append(e)
  return e
}
function button(parent,text,action){return element(parent,'button',text,action)}
const statusText=text=>{$('status').textContent=text}
function reset(){
  if(busy)return
  $('download').hidden=false
  $('feedback').hidden=true
  statusText('READY')
}
function feedback(status,text,choices,showProgress=false){
  statusText(status)
  $('download').hidden=true
  $('feedback').hidden=false
  $('message').textContent=text
  $('choices').replaceChildren()
  for(const [key,action] of Object.entries(choices))button($('choices'),key,action)
  $('progress').hidden=!showProgress
  $('progress').removeAttribute('value')
}
function fail(text){feedback('CHECK INPUT',text,{OK:reset})}
function clear(){
  if(busy)return
  menu('')
  link.value=start.value=end.value=''
  $('length').selectedIndex=0
  changed()
  refresh()
  link.focus()
}
function changed(){
  reset()
  clearTimeout(lookupTimer)
  const id=++seq
  duration=null;link.title='';updateTime()
  api.lookup('')
  if(!link.value.trim())return
  lookupTimer=setTimeout(async()=>{
    if(id!==seq||busy)return
    const url=link.value.trim()
    if(!/^(https?:\/\/|[\w.-]+\.[a-z]+\/)/i.test(url))return
    statusText('READING')
    const info=await api.lookup(url)
    if(id!==seq||busy)return
    duration=info.duration
    link.title=info.title||info.error||''
    updateTime()
    if(info.error)feedback('CHECK LINK',info.error,{Retry:changed,OK:reset})
    else statusText(duration?stamp(Math.ceil(duration)):'READY')
  },600)
}
function fill(value){
  if(!value||busy)return
  menu('')
  link.value=value.trim()
  changed()
  link.focus()
}
function spin(ms){
  until=performance.now()+ms
  if(!frame)frame=requestAnimationFrame(draw)
}
function draw(now=0){
  const m=$('meter'),c=m.getContext('2d'),pet=skin==='Pixie',eyes=skin==='Ronin'
  const w=eyes?320:pet?160:294,h=eyes?150:pet?144:46
  if(m.width!==w*2||m.height!==h*2){m.width=w*2;m.height=h*2}
  c.setTransform(2,0,0,2,0,0);c.clearRect(0,0,w,h)
  const ink=getComputedStyle($('display')).color
  const active=(busy||now<until)&&!matchMedia('(prefers-reduced-motion: reduce)').matches
  const t=active?now/180:0
  c.fillStyle=ink
  if(pet){
    const face=['..##........##..','..###......###..','..#..######..#..','..#..........#..','.#............#.','.#..##....##..#.','.#..##....##..#.','#......##......#','.#....#..#....#.','.##..........##.','...#........#...','..#..#....#..#..','..###......###..','....##.##.##....','.....##..##.....']
    const lift=Math.round(Math.abs(Math.sin(t))*2)*6
    face.forEach((line,y)=>[...line].forEach((v,x)=>{if(v==='#'&&!(lift>6&&y===5))c.fillRect(16+x*8,18+y*8-lift,8,8)}))
    if(active){c.font='24px Arial';c.fillText('♥',135,25-lift)}
  } else {
    function bars(){
      const count=eyes?24:49
      for(let i=0;i<count;i++){
        const x=eyes?16+i*5:6*i,base=eyes?98+Math.min(i*4,23)+.42*i:44
        const amp=(.65+.21*Math.sin(.32*i+t)+.13*Math.cos(.8*i-t))*(eyes?42-i*.97:43)
        if(p.wave){
          const half=amp*(.11+.34*Math.abs(Math.sin(.42*i+t)))
          c.fillRect(x,base-(eyes?17:21)-half,4,2*half)
        }else for(let j=0;j<amp;j+=4)c.fillRect(x,base-j,4,3)
      }
    }
    if(!eyes)bars()
    else for(let flip=0;flip<2;flip++){
      c.save()
      if(flip){c.translate(320,0);c.scale(-1,1)}
      const lens=new Path2D('M10,67 L138,111 132,134 49,127 14,101 Z')
      c.clip(lens)
      c.fillStyle='#081120';c.fill(lens);c.fillStyle=ink
      c.globalAlpha=.16;c.fill(lens);c.globalAlpha=1
      c.lineWidth=2.5;c.strokeStyle=ink;c.stroke(lens)
      c.shadowColor=ink;c.shadowBlur=7;bars();c.restore()
    }
  }
  if(now)frame=active?requestAnimationFrame(draw):0
}
function menu(which){
  if(busy)return
  page=which===page?'':which
  const a=$('left'),b=$('right')
  a.replaceChildren();b.replaceChildren()
  $('panels').hidden=$('title').hidden=!page
  form.hidden=!!page
  deckEl.classList.toggle('menu',!!page)
  $('history').textContent=page?'←  BACK':'↶　HISTORY'
  $('title').textContent={skins:'Choose a skin',colors:'Backlight',settings:'Settings',history:'Recent files'}[page]||''
  if(page==='skins'){
    function tile(parent,name){
      const e=button(parent,labels[name]||name,()=>{
        menu('');apply(name);folder($('folder').dataset.path);save()
      })
      e.dataset.skin=name
      const img=new Image(),mini=document.createElement('canvas')
      const narrow=['Original','Tidal','Plum'].includes(name)
      mini.width=narrow?736:1120;mini.height=narrow?504:540
      img.onload=()=>{
        const ctx=mini.getContext('2d')
        ctx.drawImage(img,0,0,mini.width,mini.height)
        const color=p.colors[name]||defaults[name]
        const box=(x,y,w,h,c=color,r=10)=>{
          ctx.fillStyle=c
          ctx.beginPath();ctx.roundRect(x,y,w,h,r);ctx.fill()
        }
        if(narrow){
          box(122,68,492,137,color,32)
          box(148,90,110,50,'#233036')
          box(148,161,430,18,'#1d293e99')
          for(let i=0;i<20;i++)box(290+i*14,132-i%6*7,10,10+i%6*7,'#222a37',1)
          box(122,225,152,43);box(280,225,144,43,'#bec3d3')
          box(447,225,164,43,'#a4b1ca')
          box(122,296,118,40,'#152033');box(252,296,189,40,'#152033')
          box(452,296,161,40,'#152033');box(122,362,490,40,'#152033')
          box(208,411,320,53,color,24)
        }else{
          box(34,207,302,43);box(34,264,150,44)
          box(187,264,149,44,'#bec4d3')
          box(34,340,302,40,'#152033');box(784,207,302,41,'#152033')
          box(784,279,302,40,'#152033');box(784,335,302,54,color,24)
          if(name==='Pixie'){
            box(431,132,258,236,color,120)
            box(505,216,28,32,'#142418',1);box(585,216,28,32,'#142418',1)
            box(542,262,38,14,'#142418',1)
          }else if(name==='Ronin'){
            ctx.fillStyle=color
            ctx.fill(new Path2D('M410 199L538 243 532 266 449 259 414 233Z M710 199L582 243 588 266 671 259 706 233Z'))
          }else{
            for(let i=0;i<14;i++)box(436+i*18,256-i%5*10,14,28+i%5*10,color,2)
          }
        }
      }
      img.src='assets/'+name+'.png'
      e.prepend(mini)
      e.classList.toggle('active',skin===name)
    }
    for(const name of ['Original','Plum','Pixie'])tile(a,name)
    tile(b,'Tidal')
    const both=element(b,'div')
    both.className='variants'
    tile(both,'Ronin');tile(both,'Visor');tile(b,'Vortex')
  }
  if(page==='colors'){
    const choose=value=>{p.colors[skin]=value;palette(value);save();menu('')}
    for(const [name,value] of Object.entries(presets)){
      const chip=button(a,name,()=>choose(value))
      chip.className='swatch';chip.style.setProperty('--chip',value)
    }
    element(b,'h3','Custom colour')
    const input=element(b,'input'),hex=element(b,'input')
    input.type='color';hex.type='text';hex.maxLength=7
    input.ariaLabel='Choose colour';hex.ariaLabel='Hex colour'
    input.value=hex.value=p.colors[skin]||defaults[skin]
    input.oninput=()=>{hex.value=input.value}
    const commit=()=>{
      const s=hex.value.replace(/^#/,'')
      if(!/^[0-9a-f]{6}$/i.test(s)){hex.value='';hex.placeholder='Try #37B89C';hex.focus();return}
      choose('#'+s)
    }
    button(b,'Use colour',commit)
    hex.onkeydown=e=>{if(e.key==='Enter')commit()}
  }
  if(page==='settings'){
    for(const [key,text] of [['reveal','Show files in Finder after saving'],['remember','Remember recent downloads']]){
      const line=element(a,'label',text),check=element(line,'input')
      check.type='checkbox';check.checked=key==='remember'?p[key]!==false:!!p[key]
      check.onchange=()=>{p[key]=check.checked;save()}
      line.prepend(check)
    }
    element(a,'p','History stays on this Mac. Clearing it keeps the files.')
    element(b,'h3','Dropwave 1.5.1')
    element(b,'p','On first use, Dropwave downloads and verifies yt-dlp, FFmpeg and Deno from GitHub.')
    button(b,ready?'Check tools':'Set up tools',()=>{menu('');begin(true)})
  }
  if(page==='history'){
    element(a,'p','Click a recent download to show it in Finder.')
    button(a,'Open save folder',()=>api.open(null))
    button(a,'Clear history',async()=>{await api.history(true);b.replaceChildren();element(b,'p','No recent files.')})
    const scroll=element(b,'div');scroll.className='scroll'
    api.history(false).then(files=>{
      if(!files.length)element(scroll,'p','No recent files.')
      for(const file of files){
        const item=button(scroll,file.split(/[\\/]/).pop(),async()=>{
          const error=await api.open(file,true)
          if(error)item.textContent=error
        })
        item.className='recent';item.title=file
      }
    })
  }
}
async function begin(setup=false){
  if(busy)return
  let args
  if(!setup){
    if(!link.value.trim())return fail('Paste a video or song link to start.')
    if(!/^(?:https?:\/\/)?(?:[^/\s.]+\.)+[^/\s.]+(?:\/\S*)?$/i.test(link.value.trim()))
      return fail('Check the link. Copy the full web address of a video or song.')
    try{args={url:link.value,format:fmt.value,quality:quality.value,...range()}}
    catch(e){return fail(e.message)}
  }
  ++seq;busy=true
  for(const node of [$('appearance'),$('history')])node.inert=true
  for(const el of form.children)if(el!==$('actions'))el.inert=true
  feedback('WORKING','Preparing…',{Cancel:()=>api.stop()},true)
  spin(200)
  let result
  try{result=await (setup?api.prepare():api.download(args))}
  catch{result={error:'Could not complete this task. Try again.'}}
  busy=false
  for(const el of [...form.children,$('appearance'),$('history')])el.inert=false
  if(result.error)return fail(result.error)
  if(result.cancelled)return reset()
  ready=true
  if(setup){reset();if(link.value)changed();return}
  const open=async reveal=>{
    const error=await api.open(result.file,reveal)
    if(error)fail(error)
  }
  feedback('SAVED',result.file.split(/[\\/]/).pop(),{Open:()=>open(false),Finder:()=>open(true),New:clear})
}
api.onProgress(({stage,percent,detail})=>{
  if(!busy)return
  $('message').textContent=[stage,detail].filter(Boolean).join(' · ')
  statusText(percent>=0?Math.floor(percent)+'%':'WORKING')
  if(percent<0)$('progress').removeAttribute('value')
  else $('progress').value=percent
})
api.onCommand(key=>{
  if(busy)return
  if(key==='new')clear()
  else if(key==='link'){menu('');link.select()}
  else menu(key)
})
for(const key of ['skins','colors','settings','history'])$(key).onclick=()=>menu(key==='history'&&page?'':key)
for(const key of ['min','close'])$(key).onclick=()=>api.window(key)
$('display').onclick=()=>{if(skin!=='Pixie'){p.wave=!p.wave;save()}spin(1500)}
$('download').onclick=()=>begin()
$('paste').onclick=async()=>{const value=await api.paste();if(value)fill(value);else fail('Copy a link, then click Paste.')}
$('folder').onclick=async()=>{const error=await api.open(null);if(error)fail(error)}
$('change').onclick=async()=>{folder(await api.folder());reset()}
for(const key of ['audio','video'])$(key).onclick=()=>{reset();setMode(key==='video');save()}
fmt.onchange=()=>{reset();setQuality();save()}
quality.onchange=()=>{reset();p.quality[fmt.value]=quality.value;refresh();save()}
$('length').onchange=()=>{reset();refresh();if(clip())start.focus()}
link.oninput=changed
link.onkeydown=e=>{if(e.key==='Enter')begin()}
for(const field of [start,end]){
  field.oninput=e=>{
    reset()
    if(!e.inputType?.startsWith('delete')&&field.selectionStart===field.value.length){
      let s=field.value.trim()
      if(/^\d{2,6}$/.test(s))s=s.slice(0,2)+':'+s.slice(2,4)+(s.length>4?':'+s.slice(4):'')
      field.value=s.replace(/^(\d{1,2}:\d{2})(\d{1,2})$/,'$1:$2')
    }
    updateTime()
  }
  field.onkeydown=e=>{
    if(e.key===':'&&field.selectionStart===field.value.length&&field.value.endsWith(':'))e.preventDefault()
    if(e.key==='Enter')begin()
  }
}
document.addEventListener('paste',e=>{
  const text=e.clipboardData.getData('text/plain')
  if(!page&&!busy&&(![start,end].includes(e.target)||/^https?:\/\//.test(text))){e.preventDefault();fill(text)}
})
document.ondragover=e=>e.preventDefault()
document.ondrop=e=>{e.preventDefault();fill(e.dataTransfer.getData('text/uri-list')||e.dataTransfer.getData('text/plain'))}
document.onkeydown=e=>{if(e.key==='Escape'&&!busy){menu('');reset()}}
async function init(){
  const state=await api.state()
  ready=state.ready
  p={colors:{},formats:{},quality:{},...state.prefs}
  setMode(!!p.video);apply(p.skin);folder(state.folder)
  reset();link.focus()
  if(!ready)await begin(true)
}
init()

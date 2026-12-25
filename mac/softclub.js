'use strict'

function softClubLights($,presets,mint,choose){
  const trigger=$('colors'),panel=$('clubLights')
  const originalTitle=trigger.title
  const items=Object.entries(presets).map(([name,value])=>{
    const item=document.createElement('button')
    item.role='menuitemradio'
    item.textContent=name
    item.tabIndex=-1
    item.dataset.light=value
    item.style.setProperty('--chip',value)
    item.onclick=()=>{
      if(panel.inert)return
      close(true)
      choose(value)
    }
    panel.append(item)
    return item
  })
  function close(focus=false){
    if(panel.inert)return
    panel.inert=true
    trigger.ariaExpanded='false'
    if(focus)trigger.focus({preventScroll:true})
  }
  function sync(value){
    close()
    trigger.title=value?'Light colour (⌘B)':originalTitle
    trigger.ariaLabel=value?'Light colour':'Backlight colour'
    trigger.ariaExpanded=value?'false':null
    trigger.ariaHasPopup=value?'menu':null
    if(!value){trigger.removeAttribute('aria-controls');return}
    trigger.setAttribute('aria-controls',panel.id)
    const current=value.toLowerCase()===mint?presets.Seafoam:value.toLowerCase()==='#ff4519'?presets.Amber:value.toLowerCase()
    for(const item of items)item.ariaChecked=String(item.dataset.light===current)
  }
  function toggle(){
    if(!panel.inert)return close(true)
    panel.inert=false
    trigger.ariaExpanded='true'
    const current=items.find(item=>item.ariaChecked==='true')||items[0]
    current.focus({preventScroll:true})
  }
  trigger.onkeydown=e=>{
    if(!trigger.hasAttribute('aria-controls')||!['ArrowDown','ArrowUp'].includes(e.key))return
    e.preventDefault()
    trigger.click()
  }
  panel.onkeydown=e=>{
    const i=items.indexOf(e.target),n=items.length
    const next={ArrowDown:(i+2)%n,ArrowUp:(i+n-2)%n,ArrowLeft:(i+n-1)%n,ArrowRight:(i+1)%n,Home:0,End:n-1}
    if(e.key==='Tab'){close(true);return}
    if(e.key==='Escape'){e.preventDefault();e.stopPropagation();close(true);return}
    if(!Object.hasOwn(next,e.key))return
    e.preventDefault()
    $('deck').toggleAttribute('data-tabbing',true)
    items[next[e.key]].focus({preventScroll:true})
  }
  const outside=e=>{if(!panel.inert&&!panel.contains(e.target)&&!trigger.contains(e.target))close()}
  document.addEventListener('pointerdown',outside,true)
  document.addEventListener('focusin',outside)
  window.addEventListener('blur',()=>close())
  return {toggle,close,sync}
}

// Keep Dropwave's native selects as the source of truth for saved options,
// downloads and skin changes. The two LCD docks are a view onto those fields.
function softClubDock($){
  const dock=$('outputDock'), list=$('dockOptions'), length=$('length')
  const choices=[$('format'),$('quality')], tabs=[$('formatTab'),$('qualityTab')]
  const times=[...$('lengthDock').querySelectorAll('button')]
  // Chromium treats a clicked text field as :focus-visible. Only show a
  // navigation cue for Tab users, including when a menu returns focus.
  const deck=$('deck')
  document.addEventListener('keydown',e=>{
    if(e.key==='Tab')deck.toggleAttribute('data-tabbing',true)
  },true)
  document.addEventListener('pointerdown',()=>deck.removeAttribute('data-tabbing'),true)

  // The moving white key reveals a stationary dark print of both legends.
  // It can reverse mid-slide without crossing light text over a light key.
  function makeKey(buttons){
    const key=document.createElement('div'), print=document.createElement('div')
    key.setAttribute('aria-hidden','true')
    key.className='dockKey'
    for(const button of buttons){
      const ink=document.createElement('span')
      ink.append(...Array.from(button.childNodes,node=>node.cloneNode(true)))
      print.append(ink)
    }
    key.append(print)
    buttons[0].parentElement.after(key)
    return print.children
  }
  const legends=makeKey(tabs)
  makeKey(times)
  const notes={
    MP3:'Universal',M4A:'AAC audio',WAV:'Uncompressed',FLAC:'Lossless',Opus:'Compact',
    MP4:'Universal',MKV:'Matroska',WebM:'Web video',
    '320 kbps':'Highest','256 kbps':'High','192 kbps':'Standard','128 kbps':'Compact',
    Best:'Original resolution','2160p':'2160p','1440p':'QHD','1080p':'Full HD','720p':'HD','480p':'SD','360p':'Small file'
  }
  const display=v=>v==='Best'?'Best available':v==='2160p'?'Up to 4K':/^\d+p$/.test(v)?'Up to '+v:v
  let open=-1,cursor=-1
  function close(focus=false){
    if(open<0)return
    const tab=tabs[open]
    open=-1
    dock.classList.remove('expanded')
    tab.ariaExpanded='false'
    if(focus)tab.focus({preventScroll:true})
    list.inert=true
    list.removeAttribute('aria-activedescendant')
  }
  function point(index){
    const row=list.children[index]
    if(!row)return
    cursor=index
    list.setAttribute('aria-activedescendant',row.id)
    if(row.offsetTop<list.scrollTop)list.scrollTop=row.offsetTop
    if(row.offsetTop+row.offsetHeight>list.scrollTop+list.clientHeight)
      list.scrollTop=row.offsetTop+row.offsetHeight-list.clientHeight
    for(const child of list.children)child.classList.toggle('pointed',child===row)
  }
  function select(index){
    if(open<0)return
    const field=choices[open]
    close(true)
    field.selectedIndex=index
    field.dispatchEvent(new Event('change'))
  }
  function expand(which,keyboard){
    if(choices[which].disabled)return
    open=which
    const field=choices[open], tab=tabs[open]
    tabs.forEach((t,i)=>t.ariaExpanded=String(i===open))
    dock.dataset.side=field.id
    dock.classList.add('expanded')
    list.inert=false
    list.classList.toggle('keyboard',keyboard)
    list.ariaLabel=tab.title
    list.replaceChildren(...Array.from(field.options,(option,i)=>{
      const row=document.createElement('div'), label=document.createElement('span')
      row.id='dockOption'+i
      row.role='option'
      row.ariaSelected=String(option.selected)
      label.textContent=notes[option.value]||''
      row.append(tab.querySelector('svg').cloneNode(true),display(option.value),label)
      row.onclick=()=>select(i)
      return row
    }))
    list.focus({preventScroll:true})
    list.scrollTop=Math.max(0,field.selectedIndex-1)*list.firstElementChild.offsetHeight
    point(field.selectedIndex)
  }
  tabs.forEach((tab,i)=>{
    tab.onclick=e=>open===i?close(true):expand(i,e.detail===0)
    tab.onkeydown=e=>{
      if(e.key==='ArrowDown'||e.key==='ArrowUp'){e.preventDefault();expand(i,true)}
      if((e.key==='ArrowLeft'||e.key==='ArrowRight')&&!tabs[1-i].disabled){
        e.preventDefault()
        if(open===-1)tabs[1-i].focus()
        else expand(1-i,true)
      }
    }
  })
  list.onpointermove=()=>list.classList.remove('keyboard')
  list.onkeydown=e=>{
    if(open<0||e.altKey||e.ctrlKey||e.metaKey)return
    const last=list.childElementCount-1
    switch(e.key){
      case 'ArrowDown':point(cursor===last?0:cursor+1);break
      case 'ArrowUp':point(cursor===0?last:cursor-1);break
      case 'ArrowLeft':case 'ArrowRight':expand(1-open,true);break
      case 'Home':point(0);break
      case 'End':point(last);break
      case 'PageDown':point(Math.min(last,cursor+3));break
      case 'PageUp':point(Math.max(0,cursor-3));break
      case 'Enter':case ' ':select(cursor);break
      default:return
    }
    list.classList.add('keyboard')
    e.preventDefault()
  }
  dock.addEventListener('keydown',e=>{
    if(open<0)return
    if(e.key==='Escape'){e.preventDefault();e.stopPropagation();close(true)}
    if(e.key==='Tab')close(true)
  })
  const outside=e=>{if(open>=0&&!dock.contains(e.target))close()}
  document.addEventListener('pointerdown',outside,true)
  document.addEventListener('focusin',outside)
  window.addEventListener('blur',()=>close())
  times.forEach((button,i)=>{
    button.onclick=()=>{
      if(i===length.selectedIndex)return
      length.selectedIndex=i
      length.dispatchEvent(new Event('change'))
    }
    button.onkeydown=e=>{
      if(!['ArrowLeft','ArrowUp','ArrowDown','ArrowRight','Home','End'].includes(e.key))return
      e.preventDefault()
      const other=times[e.key==='Home'?0:e.key==='End'?1:1-i]
      other.click()
      other.focus()
    }
  })
  function sync(){
    close()
    tabs.forEach((tab,i)=>{
      const field=choices[i]
      tab.disabled=field.disabled
      const value=field.disabled?'Lossless':display(field.value)
      tab.querySelector('span').textContent=value
      legends[i].querySelector('span').textContent=value
      legends[i].classList.toggle('disabled',field.disabled)
      tab.ariaLabel=tab.title+', '+value
    })
    times.forEach((button,i)=>{
      button.ariaChecked=String(length.selectedIndex===i)
      button.tabIndex=length.selectedIndex===i?0:-1
    })
  }
  return {close,sync}
}

// Both the atlas and the flat front render have the mint spill baked in.
// Extract just that hue, keeping the lightness of specular highlights.
function clubHue(value,name){
  if(!/^#[\da-f]{6}$/i.test(value)||name==='Tidal'||name==='Plum')return null
  if(name==='Vortex'?value==='#ff4519':['#99fbe4','#49ffcf'].includes(value.toLowerCase()))return null
  const rgb=value.slice(1).match(/../g).map(v=>parseInt(v,16))
  const low=Math.min(...rgb),range=Math.max(...rgb)-low
  if(!range)return [1,1,1]
  const hue=rgb.map(v=>(v-low)/range)
  const lift=.1*(1-hue[1])
  return hue.map(v=>v+(1-v)*lift)
}

function lightClubImage(ctx,value,name){
  const hue=clubHue(value,name)
  if(!hue)return
  const pixels=ctx.getImageData(0,0,ctx.canvas.width,ctx.canvas.height),data=pixels.data
  const smooth=(lo,hi,x)=>{
    const t=Math.max(0,Math.min(1,(x-lo)/(hi-lo)))
    return t*t*(3-2*t)
  }
  for(let i=0;i<data.length;i+=4){
    const red=data[i],green=data[i+1],blue=data[i+2],p=green-red
    if(name==='Pixie'){
      const x=i/4%pixels.width*1360/pixels.width,y=Math.floor(i/4/pixels.width)*600/pixels.height
      if(y<159||y>177||Math.abs(Math.abs(x-680)-403)>45)continue
    }
    if(name==='Vortex'){
      const x=i/4%pixels.width*1360/pixels.width,y=Math.floor(i/4/pixels.width)*600/pixels.height
      if(y>441&&y<503&&(x>125&&x<449||x>927&&x<1221))continue
      const power=(red-blue)*smooth(5,32,red-green)*smooth(2,20,green-blue)
      if(power<=0)continue
      const weight=power/(red-blue)
      for(let j=0;j<3;j++)data[i+j]+=(blue-data[i+j])*weight+power*hue[j]
      continue
    }
    if(p<=2||blue<=red)continue
    const q=(blue-red)/p
    if(q<=.22||q>=1.48)continue
    const weight=smooth(44,70,Math.max(green,blue))*smooth(2,24,p)*smooth(.22,.62,q)*(1-smooth(1,1.48,q))
    const power=(Math.max(green,blue)-red)*weight
    data[i]=red+power*hue[0]
    data[i+1]=green+(red-green)*weight+power*hue[1]
    data[i+2]=blue+(red-blue)*weight+power*hue[2]
  }
  ctx.putImageData(pixels,0,0)
}

// The exported meshes share the deck's logical coordinate space. Undo the
// perspective at rest so rotating keeps both meshes and the LCD plane in sync.
function clubModel(canvas,parts,name){
  const options={alpha:true,antialias:true}
  const gl=canvas.getContext('webgl2',options)||canvas.getContext('webgl',options)
  if(!gl||(!gl.drawElementsInstanced&&!gl.getExtension('OES_element_index_uint')))throw Error('WebGL unavailable')
  const program=gl.createProgram()
  function shader(type,source){
    const s=gl.createShader(type)
    gl.shaderSource(s,source)
    gl.compileShader(s)
    if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s))
    gl.attachShader(program,s)
    gl.deleteShader(s)
  }
  shader(gl.VERTEX_SHADER,`
    attribute vec3 position;
    attribute vec2 normalXY;
    varying vec2 reflection;
    attribute vec2 uv;
    uniform vec3 pivot;
    uniform vec4 turn;
    varying vec2 coord;
    void main() {
      vec3 p=position-pivot;
      p.xy*=1.0-p.z/3000.0;
      p.yz=vec2(turn.z*p.y-turn.w*p.z,turn.w*p.y+turn.z*p.z);
      p.xz=vec2(turn.x*p.x+turn.y*p.z,turn.x*p.z-turn.y*p.x);
      gl_Position=vec4(p.xy/vec2(${canvas.width/4}.0,${canvas.height/4}.0),-p.z/1550.,1.0-p.z/3000.0);
      coord=uv;
      reflection=normalXY+vec2(turn.y,-turn.w);
    }
  `)
  shader(gl.FRAGMENT_SHADER,`
    precision highp float;
    uniform sampler2D atlas;
    uniform vec4 lightHue;
    uniform vec4 turn;
    varying vec2 reflection;
    float strip(float a,float b) { return exp(-a*a*a*a-b*b); }
    varying vec2 coord;
    void main() {
      vec4 texel=texture2D(atlas,coord);
      vec3 c=texel.rgb;
      float p=c.g-c.r;
      if(lightHue.a>1.5){
        vec2 pt=coord*vec2(1360.,600.);
        bool key=pt.y>441. && pt.y<503. && ((pt.x>125. && pt.x<449.) || (pt.x>927. && pt.x<1221.));
        if(!key){
          float weight=smoothstep(5./255.,32./255.,c.r-c.g)*smoothstep(2./255.,20./255.,c.g-c.b);
          c=mix(c,vec3(c.b)+(c.r-c.b)*lightHue.rgb,weight);
        }
      } else if(lightHue.a>0. && p>2./255. && c.b>c.r && ${name==='Pixie'?'abs(coord.y*760.-168.)<9. && abs(abs(coord.x*1360.-680.)-403.)<45.':'true'} ){
        float q=(c.b-c.r)/p;
        float weight=smoothstep(44./255.,70./255.,max(c.g,c.b))*smoothstep(2./255.,24./255.,p)
                     *smoothstep(.22,.62,q)*(1.-smoothstep(1.,1.48,q));
        c=mix(c,vec3(c.r)+(max(c.g,c.b)-c.r)*lightHue.rgb,weight);
      }
      ${name==='Gundam'?'':`
      float x=reflection.x,y=reflection.y;
      float key=60.*strip((x+.16)/.52,(y-.245+.23*x)/.063);
      float side=40.*strip((y-.05)/.49,(x-.436-.13*y)/.038);
      float rim=63.*strip((y-.2)/.4,(x+.715+.08*y)/.087);
      float kick=25.*strip((x-.26)/.48,(y+.298-.08*x)/.033);
      c=mix(c,vec3(.937,.973,1.),smoothstep(0.,.057,length(turn.yw))*(key+side+rim+kick)/255.);
      `}
      gl_FragColor=${name==='Gundam'?'vec4(c,1.)':'vec4(c*texel.a,texel.a)'};
    }
  `)
  gl.linkProgram(program)
  if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program))
  gl.useProgram(program)
  gl.enable(gl.DEPTH_TEST)
  gl.enable(gl.CULL_FACE)
  const turn=gl.getUniformLocation(program,'turn'),pivot=gl.getUniformLocation(program,'pivot')
  const lightHue=gl.getUniformLocation(program,'lightHue')
  const pos=gl.getAttribLocation(program,'position'),uv=gl.getAttribLocation(program,'uv')
  const norm=name==='Gundam'?-1:gl.getAttribLocation(program,'normalXY')
  if(norm>=0)gl.enableVertexAttribArray(norm)
  gl.enableVertexAttribArray(pos)
  gl.enableVertexAttribArray(uv)

  function buffer(type,data){
    const obj=gl.createBuffer()
    gl.bindBuffer(type,obj)
    gl.bufferData(type,data,gl.STATIC_DRAW)
    return obj
  }
  const draw=parts.map(([file,image])=>{
    const origin=new Float32Array(file.slice(0,12))
    const [vertices,indices]=new Uint32Array(file,12,2)
    const offset=20+vertices*20+indices*4
    if(!indices||file.byteLength!==offset+(name==='Gundam'?0:vertices*8))throw Error('Invalid Dropwave mesh')
    const vbo=buffer(gl.ARRAY_BUFFER,new Float32Array(file,20,vertices*5))
    const ibo=buffer(gl.ELEMENT_ARRAY_BUFFER,new Uint32Array(file,20+vertices*20,indices))
    const normals=norm<0?null:buffer(gl.ARRAY_BUFFER,new Float32Array(file,offset,vertices*2))
    const texture=gl.createTexture()
    gl.bindTexture(gl.TEXTURE_2D,texture)
    gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image)
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR)
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE)
    gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE)
    return ()=>{
      gl.uniform3fv(pivot,origin)
      gl.bindTexture(gl.TEXTURE_2D,texture)
      if(norm>=0){
        gl.bindBuffer(gl.ARRAY_BUFFER,normals)
        gl.vertexAttribPointer(norm,2,gl.FLOAT,false,8,0)
      }
      gl.bindBuffer(gl.ARRAY_BUFFER,vbo)
      gl.vertexAttribPointer(pos,3,gl.FLOAT,false,20,0)
      gl.vertexAttribPointer(uv,2,gl.FLOAT,false,20,12)
      gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER,ibo)
      gl.drawElements(gl.TRIANGLES,indices,gl.UNSIGNED_INT,0)
    }
  })
  if(gl.getError()!==gl.NO_ERROR)throw Error('Could not upload Dropwave assets')
  return {
    light(hue){gl.uniform4f(lightHue,...(hue||[0,0,0]),hue?(name==='Vortex'?2:1):0)},
    render(yaw,pitch){
      gl.clear(gl.COLOR_BUFFER_BIT|gl.DEPTH_BUFFER_BIT)
      gl.uniform4f(turn,Math.cos(yaw),Math.sin(yaw),Math.cos(pitch),Math.sin(pitch))
      for(const part of draw)part()
    },
    dispose(){gl.getExtension('WEBGL_lose_context')?.loseContext()}
  }
}

function softClubHead(deck,canvas,api){
  const reduced=matchMedia('(prefers-reduced-motion: reduce)')
  const surface=document.getElementById('surface'),display=document.getElementById('display')
  let root,name,width,height
  let session,model,front,colour,glass,raf=0,last=0
  const x={angle:0,target:0,speed:0},y={...x}
  function light(value){
    colour=value
    if(model){
      model.light(clubHue(value,name))
      model.render(x.angle,y.angle)
    }
    if(front&&(!model||name!=='Gundam')){
      const ctx=canvas.getContext('2d',{willReadFrequently:true})
      ctx.clearRect(0,0,canvas.width,canvas.height)
      ctx.drawImage(front,0,0)
      lightClubImage(ctx,value,name)
    }
  }

  // Exact critically damped spring step, independent of display refresh rate.
  function step(axis,dt){
    const d=axis.angle-axis.target,k=axis.speed+20*d,decay=Math.exp(-20*dt)
    axis.angle=axis.target+(d+k*dt)*decay
    axis.speed=(axis.speed-20*k*dt)*decay
    if(Math.abs(axis.angle-axis.target)<.00001&&Math.abs(axis.speed)<.0002){
      axis.angle=axis.target
      axis.speed=0
    }
  }
  function tick(now){
    const dt=Math.max(0,(now-last)/1000)
    last=now
    step(x,dt);step(y,dt)
    const turned=!!(x.angle||y.angle)
    deck.classList.toggle('tilted',turned)
    model.render(x.angle,y.angle)
    // The central pet and rotor displays sit above the wing/control plane.
    const relief=name==='Pixie'?83:name==='Vortex'?101:0
    display.style.translate=turned&&relief?`${relief*Math.sin(x.angle)}px ${relief*Math.sin(y.angle)}px`:''
    // CSS has a downward Y axis. The control surface sits at z=7 (45 from pivot).
    surface.style.transform=x.angle||y.angle?
      `perspective(3000px) rotateY(${x.angle}rad) rotateX(${-y.angle}rad) translateZ(45px) scale(.985)`:''
    raf=x.speed||y.speed||x.angle!==x.target||y.angle!==y.target?requestAnimationFrame(tick):0
  }
  function aim(point){
    if(!model)return
    const box=deck.getBoundingClientRect()
    const dx=point?(point.x-box.left)*width/box.width-width/2:0
    const dy=point?(point.y-box.top)*height/box.height-height/2:0
    const outside=Math.hypot(Math.max(0,Math.abs(dx)-width/2),Math.max(0,Math.abs(dy)-height/2))
    const t=Math.min(1,outside/165),strength=t*t*(3-2*t)*Math.PI/180
    const clamp=n=>Math.min(1,Math.max(-1,n))
    x.target=5.2*strength*clamp(dx/(width/2+40))
    y.target=3.8*strength*clamp(dy/(height/2+95))
    if(!raf&&(x.angle!==x.target||y.angle!==y.target)){
      last=performance.now()
      raf=requestAnimationFrame(tick)
    }
  }
  function stop(){
    if(!model)return
    cancelAnimationFrame(raf)
    raf=x.angle=x.target=x.speed=y.angle=y.target=y.speed=0
    surface.style.transform=''
    display.style.translate=''
    deck.classList.remove('mesh-ready','tilted')
    document.getElementById('clubMesh').remove()
    api.track(false)
    model.dispose()
    model=null
  }
  async function image(file,dir=root){
    const img=new Image()
    img.src=dir+file+'.png'
    await img.decode()
    return img
  }
  // The atlas and front plate use the same screen UVs. Bake in the curved
  // glass once before uploading, so the reflections follow the mesh.
  function displayMap(){
    return glass??=image('glass','assets/SoftClub/').catch(()=>null)
  }
  function withScreens(source,map,target=new OffscreenCanvas(source.naturalWidth,source.naturalHeight)){
    const ctx=target.getContext('2d')
    ctx.drawImage(source,0,0,target.width,target.height)
    if(map)ctx.drawImage(map,0,0,target.width,target.height)
    return target
  }
  async function preview(target,image,value,skin){
    withScreens(image,skin==='Gundam'?await displayMap():null,target)
    lightClubImage(target.getContext('2d'),value,skin)
  }
  async function load(signal){
    // Present the complete front view immediately and keep it for reduced motion,
    // a missing asset, unsupported hardware or a lost graphics context.
    const plate=document.getElementById('shell')
    const gundam=name==='Gundam'
    const [head,map]=await Promise.all([gundam?image('head-3-2').catch(()=>null):null,
      gundam?displayMap():null,plate.decode().catch(()=>{})])
    if(signal.aborted)return
    if(plate.naturalWidth){
      front=withScreens(plate,map)
      if(head)front.getContext('2d').drawImage(head,480,0)
      canvas.width=plate.naturalWidth
      canvas.height=plate.naturalHeight
      light(colour)
      deck.classList.add('front-ready')
    }
    deck.classList.add('head-ready')
    if(reduced.matches)return
    const mesh=async part=>{
      const response=await fetch(root+part+'.bin',{signal})
      if(!response.ok)throw Error('Missing mesh '+part)
      return response.arrayBuffer()
    }
    const parts=gundam?await Promise.all(['wings','head'].map(part=>
      Promise.all([mesh(part),image(part+'-atlas')]))):[[await mesh('body'),name==='Pixie'?await image('body-atlas'):front]]
    if(signal.aborted)return
    if(map)parts[0][1]=withScreens(parts[0][1],map)
    const view=document.createElement('canvas')
    view.id='clubMesh'
    view.setAttribute('aria-hidden','true')
    view.width=width*2;view.height=height*2
    model=clubModel(view,parts,name)
    view.addEventListener('webglcontextlost',()=>{
      if(!signal.aborted){stop();light(colour)}
    })
    surface.before(view)
    light(colour)
    deck.classList.add('mesh-ready')
    api.track(true)
  }
  function enable(skin,dir){
    session?.abort()
    stop()
    deck.classList.remove('head-ready','front-ready')
    front=null
    canvas.width=canvas.height=0
    name=skin;root=dir
    width=deck.offsetWidth||parseInt(getComputedStyle(deck).width)
    height=deck.offsetHeight||parseInt(getComputedStyle(deck).height)
    session=new AbortController()
    load(session.signal).catch(err=>{
      if(err.name!=='AbortError')console.warn('Dropwave static mode:',err.message)
    })
  }
  reduced.addEventListener('change',()=>{if(session)enable(name,root)})
  api.onPointer(aim)
  return {enable,light,preview}
}

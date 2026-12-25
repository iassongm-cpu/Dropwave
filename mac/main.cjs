'use strict'
const {app, BrowserWindow, Menu, screen, dialog, clipboard, ipcMain, shell, session}=require('electron')
const fs=require('node:fs'), path=require('node:path')
const {pathToFileURL}=require('node:url')
const setup=require('./tools.cjs')
const media=require('./media.cjs')
const root=path.join(__dirname,'index.html')
const testing=process.argv.includes('--smoke-test') && fs.existsSync(path.join(__dirname,'smoke.cjs'))
if(testing) app.setPath('userData',fs.mkdtempSync(path.join(app.getPath('temp'),'DropwaveSmoke-')))
const profile=app.getPath('userData')
const config=path.join(profile,'settings.json')
if(testing)require('./smoke.cjs').configure(setup,profile)
let win, prefs={}, tools, task, lookup
try { prefs=JSON.parse(fs.readFileSync(config,'utf8')) || {} } catch {}
if(!Array.isArray(prefs.history)) prefs.history=[]
const skins=['Gundam','Pixie','Vortex','Tidal','Plum']
if(!skins.includes(prefs.skin)){
  prefs.skin='Gundam'
  prefs.colors={...prefs.colors}
  if(!prefs.colors.Gundam&&prefs.colors.SoftClub)prefs.colors.Gundam=prefs.colors.SoftClub
  for(const key of Object.keys(prefs.colors))if(!skins.includes(key))delete prefs.colors[key]
  if(fs.existsSync(config))save()
}
function save(){
  fs.mkdirSync(profile,{recursive:true})
  fs.writeFileSync(config+'.tmp',JSON.stringify(prefs),{mode:0o600})
  fs.renameSync(config+'.tmp',config)
}
let pointerTimer
function fit(wide){
  const box=win.getBounds(), area=screen.getDisplayMatching(box).workArea
  const w=wide?1360:736,h=wide?600:504
  const scale=Math.min(1,(area.width-4)/w,(area.height-4)/h)
  const width=Math.floor(w*scale),height=Math.floor(h*scale)
  const x=Math.max(area.x,Math.min(area.x+area.width-width,Math.round(box.x+(box.width-width)/2)))
  const y=Math.max(area.y,Math.min(area.y+area.height-height,Math.round(box.y+(box.height-height)/2)))
  win.setBounds({x,y,width,height})
  clearInterval(pointerTimer)
}
const send=(name,value)=>{if(win&&!win.isDestroyed())win.webContents.send(name,value)}
function handle(name,action){
  ipcMain.handle(name,async(event,...args)=>{
    if(event.sender!==win.webContents || event.senderFrame!==win.webContents.mainFrame ||
       event.senderFrame.url!==pathToFileURL(root).href) throw Error('Unrecognised window')
    return action(...args)
  })
}
const folder=()=>prefs.folder||app.getPath('downloads')
const progress=status=>send('progress',status)
async function run(fn){
  if(task)return {error:'Finish or cancel the current download first.'}
  const controller=task=new AbortController()
  lookup?.abort()
  try {return await fn(controller.signal)}
  catch(err){return controller.signal.aborted?{cancelled:true}:{error:err.message || 'Try again.'}}
  finally{task=null}
}
const toolDir=path.join(profile,'tools')
async function prepare(signal){
  if(!tools) tools=await setup.ensureTools(toolDir,{signal,progress})
}
handle('state',()=>({prefs,folder:folder(),ready:!!tools}))
handle('fit',wide=>fit(wide))
// Use a single native coordinate source across draggable and transparent areas.
// Only send positions outside the window. All positions inside have the same pose.
handle('track',enabled=>{
  clearInterval(pointerTimer)
  if(!enabled)return
  let lastX,lastY
  pointerTimer=setInterval(()=>{
    if(!win.isVisible()||win.isMinimized())return
    const bounds=win.getContentBounds(), cursor=screen.getCursorScreenPoint()
    const x=cursor.x-bounds.x,y=cursor.y-bounds.y
    const inside=x>=0&&x<bounds.width&&y>=0&&y<bounds.height
    if(inside?lastX===null:x===lastX&&y===lastY)return
    lastX=inside?null:x
    lastY=inside?null:y
    send('pointer',inside?null:{x,y})
  },16)
})
handle('paste',()=>clipboard.readText())
handle('save',values=>{
  for(const key of ['skin','colors','video','formats','quality','wave','reveal','remember']){
    if(Object.hasOwn(values,key)) prefs[key]=values[key]
  }
  save()
})
handle('folder',async()=>{
  if(!task){
    const result=await dialog.showOpenDialog(win,{title:'Save downloads to',properties:['openDirectory','createDirectory']})
    if(!result.canceled){prefs.folder=result.filePaths[0];save()}
  }
  return folder()
})
let latest
handle('history',clear=>{
  if(clear){prefs.history=[];save()}
  return prefs.history
})
handle('open',async(file,reveal)=>{
  if(file===null) return shell.openPath(folder())
  if(!file || (file!==latest && !prefs.history.includes(file)) ||
    !/\.(mp3|wav|flac|opus|m4a|mp4|webm|mkv)$/i.test(file))return 'Select a saved media file.'
  if(!fs.existsSync(file))return 'This file has moved or been deleted.'
  if(reveal) shell.showItemInFolder(file)
  else return shell.openPath(file)
})
handle('window',key=>{
  if(key==='close')win.close()
  if(key==='min')win.minimize()
})
handle('stop',()=>{task?.abort()})
handle('prepare',()=>run(async signal=>{tools=null;await prepare(signal);return {ready:true}}))
handle('lookup',async url=>{
  lookup?.abort()
  if(!url || !tools || task)return {}
  const ctrl=lookup=new AbortController()
  try {return await media.probe(url,{tools,signal:ctrl.signal})}
  catch(err){return ctrl.signal.aborted?{}:{error:err.message}}
})
handle('download',args=>run(async signal=>{
  await prepare(signal)
  if(signal.aborted)return {cancelled:true}
  latest=await media.download({...args,folder:folder()},{tools,progress,signal})
  if(prefs.remember!==false){
    prefs.history=[latest,...prefs.history.filter(f=>f!==latest)].slice(0,30)
    save()
  }
  if(prefs.reveal) shell.showItemInFolder(latest)
  return {file:latest}
}))
function menu(){
  const action=(label,key,accelerator)=>({label,accelerator,click:()=>send('command',key)})
  Menu.setApplicationMenu(Menu.buildFromTemplate([
    {label:'Dropwave',submenu:[{role:'about'}, action('Settings…','settings','CmdOrCtrl+,'),{type:'separator'},{role:'hide'},{role:'quit'}]},
    {label:'File',submenu:[action('New download','new','CmdOrCtrl+N'),action('Media link','link','CmdOrCtrl+L'),action('History','history','CmdOrCtrl+Y'),{role:'close'}]},
    {role:'editMenu'},
    {label:'View',submenu:[action('Skins','skins','CmdOrCtrl+K'),action('Backlight','colors','CmdOrCtrl+B'),{role:'minimize'}]}
  ]))
}
function boot(){
  session.defaultSession.setPermissionRequestHandler((wc,p,callback)=>callback(false))
  menu()
  win=new BrowserWindow({width:1360,height:600,show:false,frame:false,transparent:true,hasShadow:false,
    resizable:false,fullscreenable:false,maximizable:false,backgroundColor:'#00000000',title:'Dropwave',
    webPreferences:{preload:path.join(__dirname,'preload.cjs'),contextIsolation:true,sandbox:true,nodeIntegration:false,devTools:false}})
  win.webContents.setWindowOpenHandler(()=>({action:'deny'}))
  win.webContents.on('will-navigate',event=>event.preventDefault())
  win.webContents.on('render-process-gone',()=>{if(testing)app.exit(1)})
  let quitting=false
  win.on('close',event=>{
    if(quitting)return
    if(task){
      event.preventDefault()
      if(dialog.showMessageBoxSync(win,{type:'question',message:'Cancel the current task and quit Dropwave?',buttons:['Keep working','Cancel and quit'],cancelId:0})!==1)return
      task?.abort()
      const timer=setInterval(()=>{if(!task){clearInterval(timer);quitting=true;win.close()}},80)
    }
    lookup?.abort()
  })
  win.once('ready-to-show',()=>{if(!testing)win.show()})
  win.once('closed',()=>clearInterval(pointerTimer))
  win.loadFile(root)
  if(testing) require('./smoke.cjs')(win).then(()=>app.exit(0),err=>{console.error(err);app.exit(1)})
}
if(!testing&&!app.requestSingleInstanceLock())app.quit()
else {
  app.on('second-instance',()=>{if(win){win.restore();win.show();win.focus()}})
  app.whenReady().then(boot)
  app.on('window-all-closed',()=>app.quit())
}

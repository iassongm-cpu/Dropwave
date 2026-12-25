const {contextBridge, ipcRenderer} = require('electron')
const call = channel => (...args) => ipcRenderer.invoke(channel,...args)
contextBridge.exposeInMainWorld('deck', {
  state:call('state'), fit:call('fit'), save:call('save'), folder:call('folder'),
  paste:call('paste'), window:call('window'), open:call('open'), lookup:call('lookup'),
  download:call('download'), stop:call('stop'), history:call('history'), prepare:call('prepare'),
  onProgress:fn=>ipcRenderer.on('progress',(_,state)=>fn(state)),
  track:call('track'),
  onPointer:fn=>ipcRenderer.on('pointer',(_,position)=>fn(position)),
  onCommand:fn=>ipcRenderer.on('command',(_,command)=>fn(command))
})

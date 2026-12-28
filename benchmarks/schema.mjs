import catalog from './games.json' with {type:'json'}
export const engines = ['OptiScaler F5','ShortFuse','Lecram 10.8','Deep Fried Chicken','Stuffed Turkey','HSF','Lecram v15','Lecram v16','DLSSNR-AMD']
export const apis = ['','DX9','DX10','DX11','DX12','Vulkan','OpenGL']
const keys = ['Game','Gpu','Cpu','Threads','Ram','Engine','Api','Width','Height','Passes','Scale','Strength','Flags','Factor','Stage']
const sizes = ['1280x720','1920x1080','2560x1440','3440x1440','3840x2160','5120x1440','7680x4320']
const buckets = [0,4,8,16,32,64,128]
const range = (n,min,max) => Number.isInteger(n) && n>=min && n<=max
const exact = (o,fields) => o && typeof o==='object' && !Array.isArray(o) &&
  Object.keys(o).length===fields.length && fields.every(k=>Object.hasOwn(o,k))

// Rebuild from primitive fields. Do not pass the request, headers or raw body to storage.
export function sanitize(r) {
  if (!exact(r,['Profile','Base','Rendered','Output']) || !(exact(r.Profile,keys)||exact(r.Profile,[...keys,'OS']))) return null
  const p = r.Profile
  if (typeof p.Game!=='string'||!Object.hasOwn(catalog,p.Game)|| ('OS' in p&&![0,10,11].includes(p.OS)) || typeof p.Gpu!=='string' || typeof p.Cpu!=='string' ||
    !/^(?:RTX(?:20|30|40|50)\d{2}(?:Ti)?(?:Super)?(?:Mobile)?|RX[79]\d{3}(?:XT|XTX)?)$/.test(p.Gpu) ||
    !/^(?:(?:Ryzen|Core)[3579]|Other)$/.test(p.Cpu) ||
    !buckets.includes(p.Threads) || !buckets.includes(p.Ram) ||
    !range(p.Width,1280,7680) || !range(p.Height,720,4320) || !sizes.includes(p.Width+'x'+p.Height) ||
    !range(p.Engine,0,8) || (p.Engine===8)!==p.Gpu.startsWith('RX') ||
    !range(p.Api,1,p.Engine===8?5:6) || !range(p.Passes,0,3) || !range(p.Scale,33,100) ||
    !range(p.Strength,0,100) || !range(p.Flags,0,2047) || !range(p.Factor,1,6) || !range(p.Stage,0,2) ||
    (p.Engine===8&&((p.Flags&~771)!==0||p.Api===4&&!(p.Flags&256)||p.Passes<1||p.Factor>4||p.Stage!==0)) ||
    !range(r.Base,10,360) || !range(r.Rendered,1,1000) || !range(r.Output,0,3000) ||
    (p.Factor>1)!==(r.Output>0)) return null
  return {Profile:{...Object.fromEntries(keys.map(k=>[k,p[k]])),OS:p.OS??0},Base:r.Base,Rendered:r.Rendered,Output:r.Output}
}

export function describe(r) {
  const p=r.Profile
  const engine=engines[p.Engine]+(p.Engine===8?(p.Flags&1?' · Original':' · RenoDX'):'')
  return [catalog[p.Game],engine,apis[p.Api],p.OS?'Windows '+p.OS:'Windows',p.Flags&256?'64-bit':'32-bit',
    p.Gpu.replace(/^(RTX|RX)/,'$1 '),p.Width+'×'+p.Height].join(' | ')
}
export const gamesById=catalog

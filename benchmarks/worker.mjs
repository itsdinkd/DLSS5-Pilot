import games from '../data/benchmark-games.json' with { type: "json" }

const catalog = new Set(Object.values(games))
const label = 'Benchmark Report'
const engines = ['OptiScaler F5','ShortFuse','Lecram 10.8','Deep Fried Chicken','Stuffed Turkey','HSF','Lecram v15','Lecram v16','DLSSNR-AMD']
const apis = ['','DX9','DX10','DX11','DX12','Vulkan','OpenGL']
const prefix = 'DLSS5 Pilot benchmark v1\n\n'
const keys = ['Game','Gpu','Cpu','Threads','Ram','Engine','Api','Width','Height','Passes','Scale','Strength','Flags','Factor','Stage']
const sizes = ['1280x720','1920x1080','2560x1440','3440x1440','3840x2160','5120x1440','7680x4320']
const buckets = [0,4,8,16,32,64,128]
const range = (n,min,max) => Number.isInteger(n) && n>=min && n<=max
const exact = (o,fields) => o && typeof o==='object' && !Array.isArray(o) &&
  Object.keys(o).length===fields.length && fields.every(k=>Object.hasOwn(o,k))

// Rebuild from primitive fields. Do not pass the request, headers or raw body to GitHub.
export function sanitize(r) {
  if (!exact(r,['Profile','Base','Rendered','Output']) || !exact(r.Profile,keys)) return null
  const p = r.Profile
  if (!catalog.has(p.Game) || typeof p.Gpu!=='string' || typeof p.Cpu!=='string' ||
    !/^(?:RTX(?:20|30|40|50)\d{2}(?:Ti)?(?:Super)?(?:Mobile)?|RX[79]\d{3}(?:XT|XTX)?)$/.test(p.Gpu) ||
    !/^(?:(?:Ryzen|Core)[3579]|Other)$/.test(p.Cpu) ||
    !buckets.includes(p.Threads) || !buckets.includes(p.Ram) ||
    !range(p.Width,1280,7680) || !range(p.Height,720,4320) || !sizes.includes(p.Width+'x'+p.Height) ||
    !range(p.Engine,0,8) || (p.Engine===8)!==p.Gpu.startsWith('RX') ||
    !range(p.Api,1,p.Engine===8?5:6) || !range(p.Passes,0,3) || !range(p.Scale,33,100) ||
    !range(p.Strength,0,100) || !range(p.Flags,0,2047) || !range(p.Factor,1,6) || !range(p.Stage,0,2) ||
    !range(r.Base,10,360) || !range(r.Rendered,1,1000) || !range(r.Output,0,3000) ||
    (p.Factor>1)!==(r.Output>0)) return null
  return {Profile:Object.fromEntries(keys.map(k=>[k,p[k]])),Base:r.Base,Rendered:r.Rendered,Output:r.Output}
}

function body(r) { return prefix+'~~~json\n'+JSON.stringify(r)+'\n~~~' }

export function parseIssue(issue,author) {
  if (!author || issue.pull_request || issue.user?.login!==author || issue.state!=='open' ||
      !issue.labels?.some(x=>x.name===label) || typeof issue.body!=='string' || issue.body.length>1024) return null
  try {
    const r=sanitize(JSON.parse(issue.body.split('~~~json\n')[1].split('\n~~~')[0]))
    return r && body(r)===issue.body?r:null
  } catch { return null }
}

export function summarize(reports) {
  const groups=new Map()
  for(const r of reports) {
    const key=JSON.stringify(r.Profile)
    if(!groups.has(key)) groups.set(key,new Map())
    groups.get(key).set(JSON.stringify(r),r)
  }
  return [...groups.values()].filter(g=>g.size>=3).map(g=>{
    const rows=[...g.values()]
    const median=k=>{
      const ns=rows.map(r=>r[k]).sort((a,b)=>a-b)
      return Math.round((ns[Math.floor((ns.length-1)/2)]+ns[Math.floor(ns.length/2)])/2)
    }
    return {Profile:rows[0].Profile,Base:median('Base'),Rendered:median('Rendered'),Output:median('Output'),Count:rows.length}
  })
}

const url='https://api.github.com/repos/itsdinkd/DLSS5-Pilot/issues'
let cache
async function github(env,path='',data) {
  const response=await fetch(url+path,{
    method:data?'POST':'GET',redirect:'error',
    headers:{Authorization:'Bearer '+env.PILOT_GITHUB_TOKEN,Accept:'application/vnd.github+json',
      'Content-Type':'application/json','User-Agent':'DLSS5-Pilot-reports'},
    body:data?JSON.stringify(data):undefined
  })
  if(!response.ok)throw Error()
  return response.json()
}

async function list(env) {
  if(cache && cache.expires>Date.now())return cache.rows
  const rows=[]
  for(let page=1;page<=10;page++){
    const batch=await github(env,'?state=open&labels=Benchmark%20Report&per_page=100&page='+page)
    for(const issue of batch){
      const r=parseIssue(issue,env.PILOT_AUTHOR)
      if(r)rows.push(r)
    }
    if(batch.length<100)break
  }
  cache={rows,expires:Date.now()+300000}
  return rows
}
const empty=status=>new Response(null,{status})
export default {
  async fetch(request,env) {
    const path=new URL(request.url).pathname
    if(!env.PILOT_GITHUB_TOKEN || !env.PILOT_AUTHOR)return empty(503)
    try {
      if(request.method==='GET' && path==='/v1/estimates')
        return Response.json(summarize(await list(env)),{headers:{'Cache-Control':'public, max-age=300'}})
      if(request.method!=='POST' || path!=='/v1/reports')return empty(404)
      if(!request.headers.get('content-type')?.startsWith('application/json') ||
        !range(Number(request.headers.get('content-length')),1,1024) || request.headers.has('content-encoding'))return empty(400)
      const report=sanitize(await request.json().catch(()=>null))
      if(!report)return empty(400)
      if(!(await env.SUBMISSIONS.limit({key:'pilot'})).success)return empty(429)
      const rows=await list(env)
      if(rows.some(r=>JSON.stringify(r)===JSON.stringify(report)))return empty(204)
      const p=report.Profile
      const issue=await github(env,'',{title:['Benchmark',p.Game,engines[p.Engine],apis[p.Api],p.Gpu,p.Width+'×'+p.Height].join(' · '),
        labels:[label],body:body(report)})
      if(!parseIssue(issue,env.PILOT_AUTHOR))return empty(502)
      rows.unshift(report)
      return empty(201)
    } catch {return empty(502)}
  }
}

import {sanitize,describe,gamesById} from './schema.mjs'

const reply=(data,status=200,seconds=0)=>Response.json(data,{status,headers:{
 'Cache-Control':seconds?'public, max-age='+seconds:'no-store','X-Content-Type-Options':'nosniff'
}})
const fail=status=>reply({error:status},status)
async function submit(request,db) {
  const type=request.headers.get('content-type')?.split(';')[0].trim().toLowerCase()
  if(type!=='application/json'||request.headers.has('content-encoding')||Number(request.headers.get('content-length'))>1024)return fail(400)
  const reader=request.body?.getReader()
  if(!reader)return fail(400)
  const body=new Uint8Array(1024)
  let length=0
  for(;;){
    const {value,done}=await reader.read()
    if(done)break
    if(value.byteLength+length>1024){await reader.cancel();return fail(413)}
    body.set(value,length)
    length+=value.byteLength
  }
  let r
  try{r=sanitize(JSON.parse(new TextDecoder('utf-8',{fatal:true}).decode(body.subarray(0,length))))}
  catch{return fail(400)}
  if(!r)return fail(400)
  const payload=JSON.stringify(r)
  const prior=await db.prepare('SELECT id FROM reports WHERE payload=?').bind(payload).first()
  if(prior)return reply(prior)
  const budget=await db.prepare(`INSERT INTO budget(slot,used,minute) VALUES (1,1,?)
    ON CONFLICT(slot) DO UPDATE SET minute=excluded.minute,used=CASE WHEN minute=excluded.minute THEN used+1 ELSE 1 END
    WHERE used<30 OR minute<>excluded.minute RETURNING used`).bind(Math.floor(Date.now()/60000)).first()
  if(!budget)return fail(429)
  const p=r.Profile
  const record=await db.prepare('INSERT INTO reports(title,game,engine,api,payload) VALUES (?,?,?,?,?) ON CONFLICT(payload) DO NOTHING RETURNING id')
    .bind(describe(r),p.Game,p.Engine,p.Api,payload).first()
  if(record)return reply(record,201)
  return reply(await db.prepare('SELECT id FROM reports WHERE payload=?').bind(payload).first())
}
async function estimates(db) {
  // Compute each median independently, grouping canonical profiles including all settings.
  const {results}=await db.prepare(`WITH runs AS (
    SELECT json_extract(payload,'$.Profile') AS profile,
           json_extract(payload,'$.Base') AS b,json_extract(payload,'$.Rendered') AS r,json_extract(payload,'$.Output') AS o FROM reports
  ), ranked AS (
    SELECT *,count(*) OVER(PARTITION BY profile) AS n,
      row_number() OVER(PARTITION BY profile ORDER BY b) AS ib,
      row_number() OVER(PARTITION BY profile ORDER BY r) AS ir,
      row_number() OVER(PARTITION BY profile ORDER BY o) AS io FROM runs
  ) SELECT profile, n AS Count,
    round(avg(b) FILTER (WHERE ib BETWEEN (n+1)/2 AND (n+2)/2)) AS Base,
    round(avg(r) FILTER (WHERE ir BETWEEN (n+1)/2 AND (n+2)/2)) AS Rendered,
    round(avg(o) FILTER (WHERE io BETWEEN (n+1)/2 AND (n+2)/2)) AS Output
    FROM ranked WHERE n>=3 GROUP BY profile ORDER BY n DESC,profile LIMIT 3500`).all()
  return reply(results.map(({profile,...row})=>({Profile:JSON.parse(profile),...row})),200,300)
}
// Display fixtures live only in memory. They are never inserted into reports or read by estimates().
function example(id,changes,Base,Rendered,Output=0){
  const Profile={Gpu:'RTX4090',Cpu:'Ryzen7',Threads:16,Ram:32,Api:4,Width:2560,Height:1440,
    Passes:1,Scale:100,Strength:0,Flags:256,Factor:1,Stage:0,OS:11,...changes}
  const report=sanitize({Profile,Base,Rendered,Output})
  return {id:'sample-'+id,title:describe(report),game:Profile.Game,engine:Profile.Engine,api:Profile.Api,
    payload:JSON.stringify(report)}
}
const samples=[
  example(1,{Game:'alanwake2-dx12',Engine:7,Flags:259,Factor:2,Width:3840,Height:2160},82,61,110),
  example(2,{Game:'bg3-vulkan',Engine:8,Api:5,Gpu:'RX9070XT',Strength:80,Scale:75},139,102),
  example(3,{Game:'cyberpunk2077-dx12',Engine:0,Gpu:'RTX4080Super',Cpu:'Core9',Threads:32,Ram:64,
    Flags:289,Scale:75,Strength:60,Factor:2},113,79,143),
  example(4,{Game:'subnautica-dx11',Engine:8,Api:3,Gpu:'RX7900XTX',Cpu:'Ryzen9',Threads:32,Flags:259,
    Passes:2,Strength:85,OS:10,Width:1920,Height:1080},152,91)
]
const sampleJson=JSON.stringify(samples)
const row=({id,payload,title})=>({id,title,report:JSON.parse(payload),...(typeof id==='string'?{sample:true}:{})})
async function list(url,db){
  // Only the website opts in. Union before filtering and pagination so the A–Z order stays stable.
  const show=url.searchParams.get('samples')==='1'
  const from=show?` FROM (SELECT id,title,game,engine,api,payload FROM reports UNION ALL
    SELECT value->>'id', value->>'title', value->>'game', value->>'engine', value->>'api', value->>'payload'
    FROM json_each(?))`:' FROM reports'
  const source=show?[sampleJson]:[]
  const where=[],args=[...source]
  for(const key of ['game','engine','api']){
    const value=url.searchParams.get(key)
    if(!value)continue
    if(key==='game'?!Object.hasOwn(gamesById,value):!/^\d$/.test(value))return fail(400)
    where.push(key+'=?')
    args.push(key==='game'?value:Number(value))
  }
  const q=url.searchParams.get('q')?.trim().slice(0,70)
  if(q){where.push('instr(lower(title),lower(?))>0');args.push(q)}
  const part=where.length?' WHERE '+where.join(' AND '):''
  const offset=Math.min(1e7,Math.max(0,Number(url.searchParams.get('offset'))|0))
  const [count,page,filters]=await db.batch([
    db.prepare('SELECT count(*) AS total'+from+part).bind(...args),
    db.prepare('SELECT id,title,payload'+from+part+' ORDER BY title COLLATE NOCASE,id LIMIT 25 OFFSET ?').bind(...args,offset),
    db.prepare('SELECT DISTINCT game'+from).bind(...source)
  ])
  return reply({total:count.results[0].total,rows:page.results.map(row),games:filters.results.map(r=>r.game)})
}
export async function api(request,db){
  const url=new URL(request.url),path=url.pathname
  try{
    if(request.method==='GET'){
      if(path==='/v1/estimates')return await estimates(db)
      if(path==='/v1/reports')return await list(url,db)
      if(path.startsWith('/v1/reports/sample-')){
        const hit=samples.find(s=>path==='/v1/reports/'+s.id)
        return hit?reply(row(hit)):fail(404)
      }
      if(/^\/v1\/reports\/[1-9]\d{0,9}$/.test(path)){
        const hit=await db.prepare('SELECT id,title,payload FROM reports WHERE id=?').bind(Number(path.split('/').pop())).first()
        return hit?reply(row(hit)):fail(404)
      }
    }
    if(path==='/v1/reports'&&request.method==='POST')return await submit(request,db)
    return fail(404)
  }catch{return fail(503)}
}

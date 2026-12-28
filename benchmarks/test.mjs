import assert from 'node:assert/strict'
import worker,{sanitize,parseIssue,summarize} from './worker.mjs'
const sample={Profile:{Game:'subnautica2_win64_shipping-dx12',Gpu:'RTX4090',Cpu:'Ryzen7',Threads:16,Ram:32,
 Engine:1,Api:4,Width:2560,Height:1440,Passes:1,Scale:100,Strength:0,Flags:257,Factor:1,Stage:0},Base:100,Rendered:60,Output:0}
assert.deepEqual(sanitize(sample),sample)
for (const bad of [{Name:'user'},{Cpu:'private string'},{Game:'C:/Users/test'},{Gpu:'RTX4090\nprivate'},{Api:99},{Width:[2560]}])
  assert.equal(sanitize({...sample,Profile:{...sample.Profile,...bad}}),null)
assert.equal(sanitize({...sample,IP:'address'}),null)
assert.equal(sanitize({...sample,Output:1}),null)
const env={PILOT_GITHUB_TOKEN:'fixture',PILOT_AUTHOR:'pilot-test',SUBMISSIONS:{limit:async()=>({success:true})}}
const issues=[]
globalThis.fetch=async(url,init)=>{
  assert.ok(url.startsWith('https://api.github.com/repos/itsdinkd/DLSS5-Pilot/issues'))
  assert.equal(init.headers.Authorization,'Bearer fixture')
  if(init.method==='GET')return Response.json([])
  const data=JSON.parse(init.body)
  assert.ok(data.title.includes("ShortFuse · DX12 · RTX4090"))
  assert.deepEqual(data.labels,['Benchmark Report'])
  assert.ok(!init.body.includes('private')&&!JSON.stringify(init.headers).includes('private'))
  const issue={...data,state:'open',user:{login:'pilot-test'},labels:[{name:'Benchmark Report'}]}
  issues.push(issue)
  return Response.json(issue)
}
async function post(r) {
  const body=JSON.stringify(r)
  return (await worker.fetch(new Request('https://example.test/v1/reports',{method:'POST',body,
    headers:{'content-type':'application/json','content-length':String(body.length),'x-forwarded-for':'private'}}),env)).status
}
assert.equal(await post({...sample,Extra:'private'}),400)
assert.equal(await post(sample),201)
assert.equal(await post(sample),204)
assert.equal(issues.length,1)
assert.equal(parseIssue(issues[0],'another'),null)
assert.equal(parseIssue({...issues[0],state:'closed'},env.PILOT_AUTHOR),null)
assert.deepEqual(summarize([sample,sample,sample]),[])
for(const Rendered of [61,120])assert.equal(await post({...sample,Rendered}),201)
const feed=await worker.fetch(new Request('https://example.test/v1/estimates'),env)
assert.deepEqual(await feed.json(),[{...sample,Rendered:61,Count:3}])
console.log('Mock API, strict schema, privacy, duplicates, author, moderation and median checks passed.')

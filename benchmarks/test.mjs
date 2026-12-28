import assert from 'node:assert/strict'
import {readFileSync} from 'node:fs'
import {DatabaseSync} from 'node:sqlite'
import {api} from './api.mjs'
import {sanitize,describe,gamesById} from './schema.mjs'

const games=JSON.parse(readFileSync(new URL('../data/benchmark-games.json',import.meta.url)))
assert.deepEqual(new Set(Object.keys(gamesById)),new Set(Object.values(games)))
const sql=new DatabaseSync(':memory:')
sql.exec(readFileSync(new URL('./schema.sql',import.meta.url),'utf8'))
const db={
  prepare(s){
    const stmt=sql.prepare(s)
    let args=[]
    return {bind(...params){args=params;return this},first:()=>stmt.get(...args),all:()=>({results:stmt.all(...args)})}
  },
  batch(stmts){return stmts.map(s=>s.all())}
}
const sample={Profile:{Game:'subnautica2_win64_shipping-dx12',Gpu:'RTX4090',Cpu:'Ryzen7',Threads:16,Ram:32,
 Engine:1,Api:4,Width:2560,Height:1440,Passes:1,Scale:100,Strength:0,Flags:257,Factor:1,Stage:0,OS:11},Base:100,Rendered:60,Output:0}
const legacy=structuredClone(sample)
delete legacy.Profile.OS
assert.equal(sanitize(legacy).Profile.OS,0)
assert.deepEqual(sanitize(sample),sample)
assert.match(describe(sample),/Subnautica 2 \| ShortFuse \| DX12 \| Windows 11 \| 64-bit/)
const post=(data)=>api(new Request('https://example.test/v1/reports',{method:'POST',headers:{'content-type':'application/json','x-forwarded-for':'private'},body:JSON.stringify(data)}),db)
const get=async path=>(await api(new Request('https://example.test/v1/'+path),db)).json()
for(const bad of [{Name:'user'},{Cpu:'private string'},{Game:'C:/Users/test'},{Game:['subnautica2_win64_shipping-dx12']},{Gpu:'RTX4090\nprivate'},{Api:99},{Width:[2560]},{OS:12},{Engine:8}])
  assert.equal((await post({...sample,Profile:{...sample.Profile,...bad}})).status,400)
for(const bad of [{IP:'address'},{Output:1},{Profile:null}] )assert.equal((await post({...sample,...bad})).status,400)
assert.equal((await post('x'.repeat(1025))).status,413)
const demo=await get('reports?samples=1')
assert.equal(demo.total,4)
assert.ok(demo.rows.every(r=>r.sample===true))
assert.deepEqual(demo.rows.map(r=>r.id),['sample-1','sample-2','sample-3','sample-4'])
assert.deepEqual(await get('reports/sample-2'),demo.rows[1])
assert.equal((await get('reports?samples=1&engine=8&api=5')).total,1)
assert.equal((await get('reports?samples=1&game=alanwake2-dx12')).total,1)
assert.equal((await get('reports')).total,0)
assert.deepEqual(await get('estimates?samples=1'),[])
assert.equal(sql.prepare('SELECT COUNT(*) AS n FROM reports').get().n,0)
assert.equal((await post(sample)).status,201)
assert.equal((await post(sample)).status,200)
assert.equal((await get('reports')).total,1)
assert.deepEqual((await get('reports/1')).report,sample)
for(const Rendered of [61,120,65]){
  if(Rendered===120)assert.deepEqual(await get('estimates'),[])
  assert.equal((await post({...sample,Rendered})).status,201)
}
assert.deepEqual(await get('estimates'),[{...sample,Rendered:63,Count:4}])
const amd={...sample,Profile:{...sample.Profile,Game:'007firstlight-dx12',Gpu:'RX9070XT',Engine:8,Api:3,Flags:3,Strength:100,Factor:2},Output:110}
assert.equal((await post(amd)).status,201)
const list=await get('reports')
assert.equal(list.total,5)
const mixed=await get('reports?samples=1')
assert.equal(mixed.total,9)
assert.equal(mixed.rows.filter(r=>r.sample).length,4)
assert.equal(mixed.rows[0].id,list.rows[0].id)
assert.deepEqual(await get('estimates?samples=1'),await get('estimates'))
assert.match(list.rows[0].title,/DLSSNR-AMD · Original \| DX11 \| Windows 11 \| 32-bit/)
assert.equal((await get('reports?engine=8&game=007firstlight-dx12&api=3')).total,1)
assert.equal((await get('reports?engine=1&api=3')).total,0)
assert.equal((await get('reports?offset=3')).rows.length,2)
assert.ok(!JSON.stringify(list).includes('private'))
sql.exec('UPDATE budget SET used=30')
assert.equal((await post({...sample,Rendered:77})).status,429)
console.log('Passed schema, privacy, catalog, imports, duplicates, rate limit, filters, sorting, detail, sample isolation and median checks.')

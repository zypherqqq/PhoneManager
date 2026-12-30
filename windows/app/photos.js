'use strict'
const http=require('node:http'),fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),qr=require('./qrcode')
const {pipeline}=require('node:stream/promises'),{Transform}=require('node:stream')
const input=require('node:readline').createInterface({input:process.stdin})
const tmp=new Set()
input.on('close',()=>process.exit())
process.on('exit',()=>{for(const f of tmp)try{fs.unlinkSync(f)}catch{}})
function format(b){
 const sig=b.toString('latin1',0,12)
 if(sig.startsWith('\xff\xd8\xff'))return 'jpg'
 if(sig.startsWith('\x89PNG\r\n\x1a\n'))return 'png'
 if(/^GIF8[79]a/.test(sig))return 'gif'
 if(sig.startsWith('RIFF')&&sig.endsWith('WEBP'))return 'webp'
 if(sig.slice(4,8)==='ftyp'){
  const brand=sig.slice(8)
  if(/^(heic|heix|hevc|hevx|mif1|msf1|heis|heif)$/.test(brand))return 'heic'
  if(['avif','avis'].includes(brand))return 'avif'
  if(brand==='qt  ')return 'mov'
  if(/^(mp4.|iso.|avc1|M4V |3gp.)$/.test(brand))return 'mp4'
 }
 if(sig.startsWith('II*\0')||sig.startsWith('MM\0*'))return 'tif'
}
input.once('line',line=>{
 const [ip,dir,key,initialAndroid]=line.split('|'),root=Buffer.from(dir,'base64').toString('utf8')
 if(!/^[0-9a-f]{32}$/.test(key)||fs.lstatSync(root).isSymbolicLink())process.exit(1)
 const route='/'+key,port=47835,url='http://'+ip+':'+port+route
 const html=fs.readFileSync(path.join(__dirname,'iphone.html'))
 let androidKey, replay=new Map()
 function setAndroid(s){androidKey=/^[a-f0-9]{32}$/.test(s||'')?Buffer.from(s,'hex'):null;replay.clear()}
 setAndroid(initialAndroid);input.on('line',setAndroid)
 let busy=0
 const space=()=>{const st=fs.statfsSync(root);return st.bavail*st.bsize-2*1024**3}
 const server=http.createServer(async(req,res)=>{
  let file
  const reply=(code,body='',type='text/plain')=>{
   if(res.destroyed)return
   res.writeHead(code,{'Content-Type':type+'; charset=utf-8','Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer','Content-Security-Policy':"default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'"});res.end(body)
  }
  if(req.headers.host!==ip+':'+port||(req.url!==route&&req.url!=='/android')||!(/^(192\.168\.|10\.|172\.(1[6-9]|2\d|3[01])\.|127\.)/).test(req.socket.remoteAddress))return reply(404)
  if(req.headers.origin&&req.headers.origin!=='http://'+ip+':'+port)return reply(403)
  if(req.url==='/android'){
   const secret=androidKey
   if(!secret||req.method!=='POST'||busy>=3)return reply(403)
   busy++
   try{
    let n=0;const chunks=[]
    for await(const chunk of req){n+=chunk.length;if(n>64*1024*1024+37)return reply(413);chunks.push(chunk)}
    if(n<37||secret!==androidKey)return reply(400)
    const data=Buffer.concat(chunks),iv=data.subarray(0,12),token=iv.toString('hex')
    const dec=crypto.createDecipheriv('aes-128-gcm',secret,iv)
    dec.setAuthTag(data.subarray(-16))
    const body=dec.update(data.subarray(12,-16));dec.final()
    if(Math.abs(Number(body.readBigInt64BE(1))-Date.now())>300000||replay.has(token))return reply(409)
    for(const [id,t] of replay){if(t>Date.now())break;replay.delete(id)}
    if(replay.size>10000)return reply(429)
    replay.set(token,Date.now()+600000)
    const payload=body.subarray(9)
    if(body[0]===0)console.log('android-ready')
    else if(body[0]===1&&payload.length<131072){
     const obj=JSON.parse(payload.toString())
     if(!/^[a-zA-Z0-9_.]{1,250}$/.test(obj.pkg)||!Number.isInteger(obj.id))return reply(400)
     const fields=[obj.pkg,obj.app,obj.title,obj.body].map(x=>Buffer.from(String(x||'').slice(0,1800)).toString('base64'))
     console.log('android '+(obj.id>>>0)+'|'+fields.join('|'))
    }else if(body[0]===2){
     const ext=format(payload)
     if(!ext||['mov','mp4'].includes(ext)||payload.length<24)return reply(415)
     const dest=path.join(root,'IMG_'+crypto.createHash('sha256').update(payload).digest('hex').slice(0,32)+'.'+ext)
     if(fs.existsSync(dest))console.log('duplicate')
     else{
      if(space()<payload.length)return reply(507)
      file=path.join(root,'.pm-'+crypto.randomUUID()+'.part');tmp.add(file)
      await fs.promises.writeFile(file,payload,{flag:'wx'})
      if(secret!==androidKey)return reply(403)
      if(!fs.existsSync(dest)){fs.renameSync(file,dest);tmp.delete(file);file=null;console.log('saved')}
     }
    }else return reply(400)
    const nonce=crypto.randomBytes(12),enc=crypto.createCipheriv('aes-128-gcm',secret,nonce)
    return reply(200,Buffer.concat([nonce,enc.update(Buffer.concat([Buffer.from([99]),iv])),enc.final(),enc.getAuthTag()]),'application/octet-stream')
   }catch{return reply(400)}finally{busy--;if(file){try{fs.unlinkSync(file)}catch{}tmp.delete(file)}}
  }
  if(req.method==='GET'){console.log('connected');return reply(200,html,'text/html')}
  if(req.method!=='POST'&&req.method!=='PUT')return reply(405)
  if(busy>=3)return reply(429)
  busy++
  try{
   const max=Math.min(16*1024**3,space())
   if(max<=0||Number(req.headers['content-length'])>max){console.log('full');return reply(507,'No space')}
   let bytes=0,start=Buffer.alloc(0),next=0
   file=path.join(root,'.pm-'+crypto.randomUUID()+'.part')
   tmp.add(file)
   const hash=crypto.createHash('sha256')
   const meter=new Transform({transform(chunk,enc,cb){
    if(start.length<24)start=Buffer.concat([start,chunk.subarray(0,24-start.length)])
    bytes+=chunk.length
    if(bytes>max||(bytes>=next&&space()<=0)){console.log('full');return cb(Error('size'))}
    if(bytes>=next){next=bytes+16*1024**2;console.log('receiving '+Math.ceil(bytes/1048576))}
    hash.update(chunk);cb(null,chunk)
   }})
   await pipeline(req,meter,fs.createWriteStream(file,{flags:'wx'}))
   const ext=format(start)
   if(!ext||bytes<24||!req.complete){console.log('invalid');return reply(415,'Expected photo or video file')}
   const dest=path.join(root,'IMG_'+hash.digest('hex').slice(0,32)+'.'+ext)
   if(fs.existsSync(dest)){console.log('duplicate');return reply(200,'duplicate')}
   fs.renameSync(file,dest);tmp.delete(file);file=null
   console.log('saved');reply(201,'saved')
  }catch(e){console.log('error');reply(400,'Failed')}
  finally{if(file){try{fs.unlinkSync(file)}catch{}tmp.delete(file)}busy--}
 })
 server.requestTimeout=0;server.setTimeout(120000)
 server.on('error',e=>{console.log(e.code==='EADDRINUSE'?'busy':'failed');process.exitCode=1;input.close()})
 server.listen(port,ip,()=>{
  const code=qr(0,'M');code.addData(url);code.make()
  console.log('ready '+code.createDataURL(6,24).split(',')[1])
 })
})

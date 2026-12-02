import http from 'node:http';
import {readFile} from 'node:fs/promises';
const root=new URL('./public/',import.meta.url);
const files=new Map([['/',['index.html','text/html; charset=utf-8']],['/style.css',['style.css','text/css; charset=utf-8']],['/app.js',['app.js','text/javascript; charset=utf-8']],['/catalog.mjs',['catalog.mjs','text/javascript; charset=utf-8']],['/mark.svg',['mark.svg','image/svg+xml']],['/duo-sw.js',['duo-sw.js','text/javascript; charset=utf-8']],['/robots.txt',['robots.txt','text/plain; charset=utf-8']]]);
const port=Number(process.env.PORT??8080);
const server=http.createServer(async(req,res)=>{
const path=(req.url||'/').split('?')[0];
res.setHeader('X-Content-Type-Options','nosniff');res.setHeader('Referrer-Policy','no-referrer');res.setHeader('Content-Security-Policy',"default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self'; font-src 'self'; connect-src 'self'; worker-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'");res.setHeader('Cache-Control','no-store');
res.setHeader('X-Frame-Options','DENY');
res.setHeader('Permissions-Policy','camera=(), microphone=(), geolocation=(), payment=()');
res.setHeader('Cross-Origin-Resource-Policy','same-origin');
res.setHeader('Cross-Origin-Opener-Policy','same-origin');
if(process.env.NODE_ENV==='production')res.setHeader('Strict-Transport-Security','max-age=31536000');
if(req.method!=='GET'&&req.method!=='HEAD'){res.writeHead(405,{Allow:'GET, HEAD'});return res.end();}
if(path==='/ready'||path==='/health'){res.writeHead(200,{'Content-Type':'text/plain'});return res.end(req.method==='HEAD'?undefined:'ok');}
const item=files.get(path);if(!item){res.writeHead(404);return res.end('Not found');}
try{const data=await readFile(new URL(item[0],root));res.writeHead(200,{'Content-Type':item[1]});res.end(req.method==='HEAD'?undefined:data);}catch{res.writeHead(500);res.end('Internal error');}
});
server.headersTimeout=10000;
server.requestTimeout=15000;
server.keepAliveTimeout=5000;
server.maxHeadersCount=100;
server.listen(port,'0.0.0.0',()=>console.log('Listening on '+server.address().port));

import {test,before,after} from 'node:test';
import assert from 'node:assert/strict';
import {spawn} from 'node:child_process';
import {once} from 'node:events';
let child,base;
before(async()=>{
 child=spawn(process.execPath,['server.mjs'],{env:{...process.env,PORT:'0'},stdio:['ignore','pipe','pipe']});
 await new Promise((resolve,reject)=>{const timer=setTimeout(()=>reject(new Error('server startup timeout')),5000);let buffer='';child.once('error',e=>{clearTimeout(timer);reject(e)});child.once('exit',code=>{clearTimeout(timer);reject(new Error('server exited '+code))});child.stdout.on('data',chunk=>{buffer+=chunk;const m=buffer.match(/Listening on (\d+)/);if(m){base='http://127.0.0.1:'+m[1];clearTimeout(timer);resolve()}})});
});
after(async()=>{if(child&&child.exitCode===null){const done=once(child,'exit');child.kill();await done;}});
test('home and security headers',async()=>{const res=await fetch(base);assert.equal(res.status,200);assert.match(await res.text(),/PULSO DIGITAL/);assert.equal(res.headers.get('cache-control'),'no-store');assert.match(res.headers.get('content-security-policy'),/frame-ancestors 'none'/);});
test('static assets use correct types',async()=>{for(const [path,type] of [['/style.css','text/css'],['/app.js','text/javascript'],['/catalog.mjs','text/javascript'],['/mark.svg','image/svg+xml'],['/duo-sw.js','text/javascript']]){const res=await fetch(base+path);assert.equal(res.status,200);assert.ok(res.headers.get('content-type').startsWith(type));}});
test('health and readiness',async()=>{for(const path of ['/health','/ready']){const res=await fetch(base+path);assert.equal(res.status,200);assert.equal(await res.text(),'ok');}});
test('old API is not exposed',async()=>{assert.equal((await fetch(base+'/api/auth/me')).status,404);assert.equal((await fetch(base+'/api/auth/login',{method:'POST'})).status,405);});
test('head and unknown routes',async()=>{const res=await fetch(base,{method:'HEAD'});assert.equal(res.status,200);assert.equal(await res.text(),'');assert.equal((await fetch(base+'/unknown')).status,404);});
test('preview is not intended for indexing',async()=>{assert.match(await(await fetch(base+'/robots.txt')).text(),/Disallow: \//);assert.match(await(await fetch(base)).text(),/noindex,nofollow/);});

test('pricing preview has four plans and no enabled purchase',async()=>{const html=await(await fetch(base)).text();assert.match(html,/id="planos"/);for(const label of ['ASSINATURA MENSAL','ASSINATURA SEMESTRAL','ASSINATURA ANUAL','taxa única'])assert.ok(html.includes(label));assert.equal((html.match(/class="plan-cta" disabled/g)||[]).length,4);});

test('pricing displays agreed preview values',async()=>{const html=await(await fetch(base)).text();for(const amount of ['47,90','239,90','399,90','39,90'])assert.ok(html.includes('R$ '+amount));assert.ok(!html.includes('RECOMENDADO'));});

test('security headers deny framing and unnecessary permissions',async()=>{const res=await fetch(base);assert.equal(res.headers.get('x-frame-options'),'DENY');assert.equal(res.headers.get('referrer-policy'),'no-referrer');assert.equal(res.headers.get('cross-origin-resource-policy'),'same-origin');assert.match(res.headers.get('permissions-policy'),/camera=\(\)/);assert.match(res.headers.get('content-security-policy'),/object-src 'none'/);assert.match(res.headers.get('content-security-policy'),/default-src 'none'/);});
test('configuration and repository files are not served',async()=>{for(const path of ['/.env','/.git/config','/server.mjs','/README.md','/Dockerfile','/catalog.test.mjs'])assert.equal((await fetch(base+path)).status,404);});

test('Portuguese brand and plan equivalents',async()=>{const html=await(await fetch(base)).text();assert.match(html,/PULSO DIGITAL/);assert.ok(!html.includes('Pulso Labs'));assert.ok(!html.includes('PULSO LABS'));assert.ok(html.includes('R$ 39,98 por mês'));assert.ok(html.includes('R$ 33,33 por mês'));});

test('accessible mobile menu and search reset markup',async()=>{const html=await(await fetch(base)).text();assert.match(html,/id="main-nav"/);assert.match(html,/id="menu-toggle"[^>]*aria-expanded="false"[^>]*aria-controls="main-nav"/);assert.match(html,/id="reset-filter"/);assert.match(html,/id="results-count" role="status"/);});


test('direct hero links to illustrative plans and plan names preserve periods',async()=>{const html=await(await fetch(base)).text();assert.match(html,/href="#planos">CONHECER OS PLANOS/);assert.match(html,/ASSINATURA MENSAL<\/span><h3>Básico<\/h3>/);assert.match(html,/ASSINATURA SEMESTRAL<\/span><h3>VIP<\/h3>/);assert.match(html,/ASSINATURA ANUAL<\/span><h3>Elite<\/h3>/);assert.match(html,/class="plan semiannual featured"/);});

test('no interactive demo or demo navigation remains',async()=>{const html=await(await fetch(base)).text();assert.ok(!html.includes('id="demonstracao"'));assert.ok(!html.includes('href="#demonstracao"'));assert.ok(!html.includes('Ver demonstração'));assert.ok(!html.includes('id="demo-match"'));});

test('FAQ has only the three requested topics and identifies proposed WhatsApp notifications as inactive',async()=>{const html=await(await fetch(base)).text();const section=html.match(/<section class="wrap section faq" id="faq">[\s\S]*?<\/section>/)[0];assert.equal((section.match(/<summary>/g)||[]).length,3);for(const title of ['Posso cancelar a assinatura?','Para quem o sistema é indicado?','O que exatamente o Bot Sinais faz?'])assert.ok(section.includes(title));assert.ok(section.includes('WhatsApp'));assert.ok(section.includes('ainda não estão ativos'));assert.ok(!section.includes('Telegram'));});

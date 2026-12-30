// Run with Node 22 and installed Edge or Chrome. Local files and a fresh profile only.
const fs=require('node:fs'), path=require('node:path'), {pathToFileURL}=require('node:url');
const {spawn,execFileSync}=require('node:child_process');
const assert=require('node:assert/strict');
process.chdir(path.join(__dirname,'..'));
fs.mkdirSync('out',{recursive:true});
const dir=fs.mkdtempSync(path.resolve('out','studio-'));
const exe=[process.env.CHROME,'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe','C:/Program Files/Google/Chrome/Application/chrome.exe'].find(x=>x&&fs.existsSync(x));
if(!exe)throw new Error('Set CHROME to your installed browser executable.');
const browser=spawn(exe,['--headless=new','--no-first-run','--no-default-browser-check','--disable-extensions','--disable-background-networking','--disable-sync','--disable-component-update','--disable-gpu','--disable-default-apps','--remote-debugging-pipe','--user-data-dir='+dir,'about:blank'],{stdio:['ignore','ignore','ignore','pipe','pipe'],windowsHide:true});
const pending=new Map(),errors=[];
let seq=0,sessionId,buffer='';
browser.stdio[4].setEncoding('utf8').on('data',chunk=>{
  const packets=(buffer+chunk).split('\0');buffer=packets.pop();
  for(const msg of packets){
    const p=JSON.parse(msg);
    if(p.method==='Runtime.exceptionThrown')errors.push(p.params.exceptionDetails.exception?.description);
    if(!pending.has(p.id))continue;
    const {resolve,reject}=pending.get(p.id);pending.delete(p.id);
    if(p.error)reject(Error(JSON.stringify(p.error)));else resolve(p.result);
  }
});
const send=(method,params={})=>new Promise((resolve,reject)=>{
  pending.set(++seq,{resolve,reject});
  browser.stdio[3].write(JSON.stringify({id:seq,method,params,sessionId})+'\0');
});
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function js(expression){
  const r=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
  if(r.exceptionDetails)throw Error(r.exceptionDetails.exception.description);
  return r.result.value;
}
async function size(width,height){
  await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});
  await sleep(160);
}
async function snap(name,whole=false){
  const p=whole?{captureBeyondViewport:true,clip:await js('({x:0,y:0,width:innerWidth,height:document.body.scrollHeight,scale:1})')}:{};
  const png=await send('Page.captureScreenshot',{format:'png',...p});
  fs.writeFileSync(name,Buffer.from(png.data,'base64'));
}
const click=selector=>js('document.querySelector('+JSON.stringify(selector)+').click()');
const command=key=>click('[data-do="'+key+'"]');
const mouse=(type,x,y,buttons=0)=>send('Input.dispatchMouseEvent',{type,x,y,buttons,button:type==='mouseMoved'&&!buttons?'none':'left',clickCount:1});
async function tests(){
  await size(1360,840);await snap('out/site.png',true);
  await click('#pause');assert(await js('document.querySelector("#meter").classList.contains("paused")'));
  const total=await js('document.querySelector("#speed").textContent');
  await js('document.querySelector("#stack button").focus()');
  const [ix,iy]=await js('(()=>{const r=document.querySelector("#stack button").getBoundingClientRect();return [r.x+9,r.y+9]})()');
  await mouse('mouseMoved',ix,iy);await sleep(220);
  assert(await js('document.querySelector("#details").hidden && !document.querySelector("button[title]")'));
  assert.equal(await js('document.querySelector("#speed").textContent'),total);
  await command('info0');await sleep(400);
  assert(await js('!document.querySelector("#details").hidden && document.querySelector("#facts").textContent.includes("Codex")'));
  assert(await js('document.querySelector("#facts").textContent.includes("质量需复查")'));
  await snap('out/site-info.png',true);
  await command('feedback');await command('vote1');
  assert.equal(await js('document.querySelector("#facts [aria-pressed=true]").textContent'),'误报');
  await command('vote1');assert(await js('!document.querySelector("#facts [aria-pressed=true]")'));
  await command('receipt');assert(await js('document.querySelector("#facts").textContent.includes("会话累计")'));
  await command('health');
  await click('.entry:nth-child(2) [data-do="info1"]');
  assert(await js('document.querySelector("#facts").textContent.includes("Claude")'));
  await js('document.dispatchEvent(new KeyboardEvent("keydown",{key:"Escape"}))');
  assert(await js('document.querySelector("#details").hidden'));
  await click('#wave');await click('#wave');
  assert(await js('document.querySelector("#details").hidden'));
  await command('chat1');assert(await js('!!document.querySelector("#exact")'));
  await command('tab1');assert.equal(await js('document.querySelectorAll("#body .track").length'),3);
  await command('tab2');assert(await js('document.querySelector("#body").textContent.includes("Ultracode")'));
  await command('tab3');assert(await js('document.querySelector("#body").textContent.includes("68%")'));
  await command('tab4');assert.equal(await js('document.querySelectorAll(".row").length'),4);
  await command('tab5');await command('skin1');await command('tone3');
  assert(await js('document.querySelector("#meter").classList.contains("light")'));
  await click('#route');assert(await js('document.querySelector("#body").textContent.includes("Claude Sonnet")'));
  await click('#reset');await click('#toggle');await sleep(400);
  assert(await js('document.querySelector("#meter").offsetHeight<70'));
  const [x,y]=await js('(()=>{const r=document.querySelector("#drag").getBoundingClientRect();return [r.x+176,r.y+25]})()');
  await mouse('mouseMoved',x,y);await mouse('mousePressed',x,y,1);await mouse('mouseMoved',1200,y,1);await mouse('mouseMoved',1359,y,1);await mouse('mouseReleased',1359,y);
  assert(await js('!document.querySelector("#grip").hidden'));
  await click('#grip');assert(await js('document.querySelector("#grip").hidden'));await click('#reset');
  await size(390,844);await sleep(420);await snap('out/site-mobile.png',true);
  for(const w of [320,360,390,768,802,1024,1536]){
    await size(w,844);
    await command('info0');await sleep(270);
    assert(await js('(()=>{const d=document.querySelector("#details"),r=d.getBoundingClientRect();return !d.hidden && r.left>=0 && r.right<=innerWidth && d.scrollWidth<=d.clientWidth+1})()'),'side details outside viewport at '+w);
    if(w===390)await snap('out/site-info-mobile.png',true);
    await click('#dismiss');
    assert(await js('document.body.scrollWidth<=innerWidth && document.querySelector("#meter").getBoundingClientRect().right<=innerWidth'));
    for(let t=0;t<6;t++){
      await command('tab'+t);
      const overflow=await js('[...document.querySelectorAll(".meterBody,.stripe,.row,.line,#body")].filter(e=>e.scrollWidth>e.clientWidth+2 || e.scrollHeight>e.clientHeight+2).map(e=>e.id||e.className)');
      assert.deepEqual(overflow,[],'Content clipped at '+w+'px in tab '+t+' ('+overflow.join(',')+')');
    }
  }
  assert.deepEqual(errors,[]);console.log('PASS quiet hover, click details, Esc, desktop, compact, drag, dock, route, styles, chat, six tabs and seven viewport widths');
}
async function record(){
  await size(960,490);
  await js('document.body.classList.add("reel")');
  await js('document.querySelector(".intro").innerHTML='+JSON.stringify('<img src="media/brand.png" width="54" height="54" alt=""><h1>WhaleBar</h1><p id="headline">看看每条对话的用量</p><div id="caption">模型、思考强度和累计 Token</div><small>Windows x64　·　模拟数据演示</small>'));
  await sleep(350);
  const steps=[
    [0,'chat','看看每条对话的用量','模型、思考强度和累计 Token'],
    [20,'chat1','点开某一条会话','累计用量与当前电脑占用'],
    [39,'tab2','这轮要开加速吗？','看看思考强度和模式建议'],
    [58,'tab4','哪些工具在忙？','分开查看各会话的 CPU 和内存'],
    [77,'skin2','换一套平台图标','标志、立绘、像素和大头'],
    [97,'tone3','切换浮窗配色','按桌面背景挑选你喜欢的颜色'],
    [115,'reset','看看每条对话的用量','模型、思考强度和累计 Token']
  ];
  fs.mkdirSync('out/reel',{recursive:true});
  for(let frame=0;frame<122;frame++){
    const then=Date.now(),s=steps.find(row=>row[0]===frame);
    if(s){
      if(s[1]==='reset')await click('#reset');
      else if(s[1]!=='chat')await command(s[1]);
      await js('document.querySelector("#headline").textContent='+JSON.stringify(s[2])+';document.querySelector("#caption").textContent='+JSON.stringify(s[3]));
    }
    await snap('out/reel/'+String(frame).padStart(3,'0')+'.png');
    await sleep(Math.max(0,100-Date.now()+then));
  }
  execFileSync('ffmpeg',['-loglevel','error','-y','-framerate','10','-i','out/reel/%03d.png','-frames:v','122','-vf','split[a][b];[a]palettegen=stats_mode=full:reserve_transparent=1[p];[b][p]paletteuse=dither=bayer:bayer_scale=3:diff_mode=rectangle','-loop','0','docs/media/preview.gif'],{windowsHide:true});
  console.log('GIF',fs.statSync('docs/media/preview.gif').size);
}
async function main(){
  const {targetId}=await send('Target.createTarget',{url:'about:blank'});
  ({sessionId}=await send('Target.attachToTarget',{targetId,flatten:true}));
  await send('Page.enable');await send('Runtime.enable');
  await send('Page.navigate',{url:pathToFileURL(path.resolve('docs/index.html')).href});
  for(let i=0;i<80;i++){await sleep(60);if(await js('document.readyState==="complete" && !!document.querySelector("#tabs button")'))break;}
  assert.deepEqual(errors,[]);
  await js('Promise.all([document.fonts.ready,...Array.from(document.images,i=>i.decode())]).then(()=>true)');
  if(process.argv.includes('--record'))await record();else await tests();
}
const timer=setTimeout(()=>{browser.kill();process.exitCode=1;console.error('Browser timed out');},90000);
main().catch(e=>{console.error(e);process.exitCode=1;}).finally(async()=>{
  clearTimeout(timer);sessionId=undefined;
  await send('Browser.close').catch(()=>{});
});
browser.once('exit',()=>{
  if(pending.size>1){console.error('Browser exited early');process.exitCode=1;}
  if(path.dirname(dir)===path.resolve('out')&&path.basename(dir).startsWith('studio-'))
    fs.rmSync(dir,{recursive:true,force:true,maxRetries:5,retryDelay:300});
});

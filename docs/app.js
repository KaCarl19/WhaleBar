(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const meter = $('meter'), stage = $('stage'), drag = $('drag');
  const samples = [
    ['登录页重构',0,'Codex','gpt-6.3-astra','仅请求','极致',325800,30300,1.7,168,'复杂排查','高','先用高档定位原因，验证通过后再试中档。'],
    ['核对发布清单',2,'Claude','Claude Opus 5.6','响应','高',189230,19800,0.8,96,'多项并行','高','清单可以拆分。并行前先确认额外用量。'],
    ['设计周末路线',3,'Gemini','Gemini 4 Carbon','日志','中',86300,12300,0.5,72,'常规对话','中','先列出行程，再核对每段的通勤时间。'],
    ['翻译产品文案',4,'DeepSeek','DeepSeek Flash','响应','低',42800,6000,0.2,53,'轻量任务','低','短文翻译先用轻量档，关键术语可以单独核对。']
  ];
  const names=['会话','思考对比','建议','额度','占用','设置'];
  const ids=['chats','effort','tips','quota','usage','settings'];
  const skins=['平台标志','柔和立绘','像素团子','Doro 大头'];
  const colors=[['薄荷','#75e5c4'],['星夜','#c4a6ff'],['杏仁','#ffb78c'],['晴空','#eaf7ff']];
  function initial() {
    return samples.map(([title,icon,platform,model,source,level,total,rate,cpu,mb,kind,effort,reason],i)=>
      ({title,icon,platform,model,source,level,total,rate,cpu,mb,kind,effort,reason,i,base:rate}));
  }
  let chats=initial(), active=null, tab=0, page='list', sort=0, cycle=0, period=60;
  let paused=matchMedia('(prefers-reduced-motion: reduce)').matches, skin=0, tone=0, timer;
  let compact=false, side=0, position=null, pointer=null, oldModel='', changed=-1;
  const fmt = n => n.toLocaleString('en-US');
  const k = n => (n/1000).toFixed(1)+'k';
  const icon = (n,s) => '<i aria-hidden="true" class="icon" style="--i:'+n+(s==null?'':';--style:'+s)+'"></i>';
  const btn = (action,label,title='',on=null) => '<button type="button" data-do="'+action+'"'+
    (title?' aria-label="'+title+'"':'')+(on===null?'':' aria-pressed="'+on+'"')+'>'+label+'</button>';
  const line = (key,val,action) => '<'+(action?'button data-do="'+action+'"':'div')+' class="line"><b>'+key+'</b><strong>'+val+(action?'　›':'')+'</strong></'+(action?'button':'div')+'>';
  function note(text) {
    clearTimeout(timer);$('note').textContent=text;$('note').classList.toggle('show',!!text);
    timer=setTimeout(()=>$('note').classList.remove('show'),2400);
  }
  function setup() {
    $('styles').innerHTML=skins.map((s,i)=>btn('skin'+i,icon(2,i),s,skin===i)).join('');
    $('tones').innerHTML=colors.map(([name,color],i)=>btn('tone'+i,'<i style="background:'+color+'"></i>',name,tone===i)).join('');
    $('tabs').innerHTML=names.map((n,i)=>btn('tab'+i,n,'',tab===i)).join('');
    $('wave').innerHTML='<i></i>'.repeat(12);
    $('stack').innerHTML=chats.map(c=>btn('info'+c.i,icon(c.icon),c.platform+' · 查看平台用量',false)).join('');
    applyStyle();choosePause(paused);
  }
  function applyStyle(){
    meter.style.setProperty('--style',skin);
    meter.style.setProperty('--accent',tone===3?'#087965':colors[tone][1]);
    meter.classList.toggle('light',tone===3);
    for(const id of ['styles','tones','tabs'])Array.from($(id).children).forEach((el,i)=>
      el.setAttribute('aria-pressed',i===({styles:skin,tones:tone,tabs:tab})[id]));
  }
  function choosePause(state){
    paused=state;
    $('pause').setAttribute('aria-label',paused?'继续动画':'暂停动画');
    $('pause').innerHTML='<svg viewBox="0 0 24 24">'+(paused?'<path d="M7 5l11 7-11 7Z"/>':'<path d="M8 5v14M16 5v14"/>')+'</svg>';
    meter.classList.toggle('paused',paused);
  }
  function update(){
    const id=active;
    const pool=id==null?chats:[chats[id]];
    const sum=key=>pool.reduce((a,c)=>a+c[key],0);
    $('speed').textContent=k(sum('rate'));
    $('scope').textContent=active==null?'4 个活跃':'全部会话 ‹';
    $('load').textContent='CPU '+sum('cpu').toFixed(1)+'%　'+sum('mb')+' MB';
    Array.from($('wave').children).forEach((bar,i)=>{
      const t=(cycle+i+(id??0)*2)*.8;
      bar.style.height=(5+Math.round(24*Math.abs(Math.sin(t)*Math.cos(t*.31))))+'px';
    });
    for(const e of document.querySelectorAll('[data-total]'))e.textContent=k(chats[+e.dataset.total].total)+' tk';
    if($('exact'))$('exact').textContent=fmt(chats[active].total);
    if($('period'))$('period').textContent='时段 '+k(Math.round(chats.reduce((sum,c)=>sum+c.total,0)*({15:.23,60:.64,360:.94})[period]))+' tk';
  }
  function render(){
    applyStyle();
    const c=chats[active??0];
    const back='<div class="context"><span>'+c.title+'</span>'+btn('all','返回会话　›')+'</div>';
    const list=[...chats];
    if(sort===1)list.sort((a,b)=>a.total-b.total);
    if(sort===2)list.sort((a,b)=>b.cpu-a.cpu);
    let view='', foot=btn('window','近 '+(period===360?'6 小时':period+' 分钟')+' ﹀')+'<span id="period"></span>'+btn('sort',['累计 ↓','累计 ↑','CPU ↓'][sort]);
    const inspect=t=>btn('info'+t.i,'i','查看「'+t.title+'」详细信息',false);
    if(tab===0 && page==='list'){
      view=list.map(t=>'<div class="entry"><button class="row'+(changed===t.i?' active':'')+'" data-do="chat'+t.i+'">'+
        icon(t.icon)+'<span class="info"><span class="title"><b>'+t.title+'</b><strong data-total="'+t.i+'">'+k(t.total)+' tk</strong></span>'+
        '<span class="model"><span>'+(changed===t.i?'↗ 路由变更':t.source)+'　'+t.model+'</span><em>思考 '+t.level+'</em></span></span></button>'+inspect(t)+'</div>').join('');
    } else if(tab===0){
      view=back+'<div class="block">会话累计 Token<strong id="exact">'+fmt(c.total)+'</strong></div>'+
        line(c.source+'模型',c.model+' · '+c.level,'tab1')+line('电脑占用',c.cpu+'%　'+c.mb+' MB','tab4');
      foot=btn('all','‹  全部会话')+btn('tab2','查看本轮建议 ›');
    } else if(tab===1){
      const values=[Math.round(c.base*.036),Math.round(c.base*.093),Math.round(c.base*.158)];
      view=back+'<div class="context"><span>平均每次响应</span>Token / 次</div>'+
        values.map((v,i)=>line(['低','中','高'][i]+'　'+fmt(v),'<span class="track"><i style="width:'+Math.round(v*100/values[2])+'%"></i></span>')).join('');
      foot='<span>同一会话和模型 · 模拟样本</span>'+btn('tab2','看建议 ›');
    } else if(tab===2){
      view=back+'<div class="block"><b class="accent">'+c.kind+'　·　建议思考 '+c.effort+'</b><br>'+c.reason+'</div>'+
        line(c.i===1?'Ultracode':'持续模式',c.i===1?'先核预算':'不开')+line('Fast 快速模式','标准');
      foot='<span>建议不会自动切换模型</span>'+btn('tab1','对比思考档 ›');
    } else if(tab===3){
      const used=[42,68,21,16][c.i];
      view=back+'<div class="block">'+c.platform+'　账号共享额度<strong>已用 '+used+'%</strong>'+
        '<span class="track" style="width:100%"><i style="width:'+used+'%"></i></span></div>'+
        line('近一小时消耗', [6,9,3,2][c.i]+' 个百分点')+line('本轮重置时间','18:00 北京时间');
      foot='<span>账号额度无法按会话分摊</span>'+btn('all','切换会话 ›');
    } else if(tab===4){
      view=list.map(t=>'<div class="entry"><button class="row'+(active===t.i?' active':'')+'" data-do="chat'+t.i+'">'+icon(t.icon)+
        '<span class="info"><span class="title"><b>'+t.title+'</b><strong>'+t.mb+' MB</strong></span><span class="model">工具进程 <em>CPU '+t.cpu+'%</em></span></span></button>'+inspect(t)+'</div>').join('');
      foot='<span>共享 0.7% · 124 MB　不分摊</span>'+btn('sort',['累计 ↓','累计 ↑','CPU ↓'][sort]);
    } else {
      view=line('平台图标',skins[skin],'skin'+(skin+1)%4)+line('浮窗配色',colors[tone][0],'tone'+(tone+1)%4)+
        line('实时动画',paused?'已暂停':'播放中','pause')+line('停靠位置','吸附到右侧','dock')+line('显示方式','收起浮窗','compact');
      foot='<span>体验版设置仅本页生效</span>'+btn('reset','恢复默认');
    }
    $('body').innerHTML='<section>'+view+'</section>';
    $('foot').innerHTML=foot;
    update();
  }
  function step(){
    cycle++;
    chats.forEach(c=>{
      c.rate=Math.round(c.base*(1+.14*Math.sin(cycle*.87+c.i*1.63)));
      c.total+=Math.round(c.rate/60);
    });
    update();
  }
  function move(x,y) {
    const box=stage.getBoundingClientRect(), main=document.querySelector('main').getBoundingClientRect();
    const width=meter.offsetWidth, height=compact?60:414;
    x=Math.max(main.left-box.left,Math.min(x,main.right-box.left-width));
    y=Math.max(main.top-box.top,Math.min(y,document.querySelector('.controls').getBoundingClientRect().top-box.top-height-8));
    meter.style.transform='none';meter.style.left=x+'px';meter.style.top=y+'px';position={x,y};
  }
  function dock(edge){
    const box=stage.getBoundingClientRect();
    side=edge;meter.classList.toggle('docked',!!edge);$('grip').hidden=!edge;
    move(edge<0?-box.left:document.documentElement.clientWidth-box.left-meter.offsetWidth,position?.y??65);
    $('hint').textContent='点边缘的声纹，展开浮窗';
  }
  function expand(show=true){
    const edge=side;
    meter.classList.remove('docked');side=0;$('grip').hidden=true;
    compact=!show;meter.classList.toggle('compact',compact);
    $('toggle').setAttribute('aria-expanded',show);$('toggle').setAttribute('aria-label',show?'收起浮窗':'展开浮窗');
    $('hint').textContent=show?'点 ⓘ 查看侧栏，拖动顶部试试贴边':'点击平台图标查看用量';
    if(edge)move(edge<0?-stage.getBoundingClientRect().left:innerWidth,position.y);
    else if(position)move(position.x,position.y);
  }
  function reposition(){
    expand();position=null;meter.style.removeProperty('transform');meter.style.removeProperty('left');meter.style.removeProperty('top');
  }
  const details=$('details');
  let detailKey='', fromCompact=false, trigger=null;
  function fitDetails(){
    if(details.hidden)return;
    const r=meter.getBoundingClientRect();
    const left=r.left, right=document.documentElement.clientWidth-r.right;
    meter.classList.toggle('inside',Math.max(left,right)<286);
    meter.classList.toggle('left',left>right);
  }
  function hideDetails(restore=false){
    if(details.hidden)return;
    meter.classList.remove('showInfo','inside','left');
    details.hidden=true;
    detailKey='';
    for(const b of meter.querySelectorAll('[data-do^="info"],#wave'))b.setAttribute('aria-pressed','false');
    if(restore && fromCompact)expand(false);
    if(restore)trigger?.focus({preventScroll:true});
    trigger=null;
  }
  const votes=['判断正确','误报','确实变差','任务变简单'];
  let paneData;
  function showPane(name){
    const {chat,health,fields}=paneData;
    const holder=$('facts');
    holder.replaceChildren();
    for(const b of $('sections').querySelectorAll('button'))b.setAttribute('aria-pressed',b.dataset.do===name);
    if(name==='feedback'){
      holder.innerHTML=votes.map((label,i)=>btn('vote'+i,label,'',chat.vote===i)).join('')+
        '<small>再次点击可撤销。演示反馈仅在本页有效。</small>';
    }else{
      const pairs=name==='health'?health:fields;
      for(const [label,value] of pairs){
        const row=document.createElement('div'), title=document.createElement('b');
        title.textContent=label;row.append(title,value);holder.append(row);
      }
    }
    holder.scrollTop=0;
  }
  function showDetails(key,button){
    if(detailKey===key){hideDetails(true);return;}
    if(details.hidden)fromCompact=compact;
    if(compact)expand();
    detailKey=key;trigger=button;
    const t=key==='summary'?null:chats[Number(key.slice(-1))];
    const pool=active===null?chats:[chats[active]];
    const fields=t?[
      [t.title,t.platform],[t.source+'模型',t.model],['思考强度',t.level],
      ['最近 60 秒',fmt(t.rate)+' Token'],['会话累计',fmt(t.total)+' Token'],
      ['工具进程','CPU '+t.cpu+'% · '+t.mb+' MB'],['本轮建议',t.reason]
    ]:[
      [active===null?'全部会话':pool[0].title,'最近 60 秒'],
      ['合计',fmt(pool.reduce((n,c)=>n+c.rate,0))+' Token'],
      ...pool.map(c=>[c.platform,fmt(c.rate)+' Token']),
      ['电脑占用',$('load').textContent]
    ];
    if(t && changed===t.i)fields.splice(2,0,['上一模型',oldModel]);
    $('stamp').textContent='点击时  '+new Date().toLocaleTimeString('zh-CN',{hour12:false,timeZone:'Asia/Shanghai'})+'  UTC+8';
    const routed=t && changed===t.i;
    const health=t?[
      fields[0],['会话状态',routed?'路由变更':['质量需复查','表现平稳','数据不足','表现平稳'][t.i]],
      [t.source+'模型',t.model],
      ...(routed?[['上一模型',oldModel],['依据','明确路由通知']]:[
        ['可比样本',[8,12,2,9][t.i]+' 条'],
        ['最近检查',['两次测试未通过','三次验证通过','暂无记录','一次验证通过'][t.i]]]),
      ['建议',routed?'先核对路由记录':t.reason]
    ]:null;
    paneData={chat:t,health,fields};
    $('sections').innerHTML=t?btn('health','状态')+btn('receipt','详情')+(routed?'':btn('feedback','反馈')):'详细信息';
    showPane(t?'health':'receipt');
    details.hidden=false;meter.classList.add('showInfo');fitDetails();
    $('facts').scrollTop=0;
    for(const b of meter.querySelectorAll('[data-do^="info"],#wave'))b.setAttribute('aria-pressed',b.dataset.do===key);
    if(meter.classList.contains('inside'))$('dismiss').focus({preventScroll:true});
  }
  function action(key){
    hideDetails();
    let match=/^(tab|skin|tone|chat)(\d)$/.exec(key);
    if(match){
      const n=Number(match[2]);
      switch(match[1]){
        case 'chat': active=n;tab=0;page='detail';expand();break;
        case 'tab': tab=n;page='list';if(n===0||n>=4)active=null;else active??=0;break;
        case 'skin': skin=n;break;
        case 'tone': tone=n;break;
      }
    } else switch(key){
      case 'all':active=null;tab=0;page='list';break;
      case 'pause':choosePause(!paused);break;
      case 'sort':sort=(sort+1)%3;break;
      case 'window':period=period===60?360:period===360?15:60;note('查看近 '+(period===360?'6 小时':period+' 分钟')+' · 累计值保持不变');break;
      case 'compact':expand(false);return;
      case 'dock':dock(1);return;
      case 'route':{
        const t=chats[1];oldModel=t.model;
        t.model=t.model.includes('Opus')?'Claude Sonnet 5.6':'Claude Opus 5.6';changed=1;
        tab=0;page='list';active=null;expand();note('模拟路由变更　'+oldModel+' → '+t.model);break;
      }
      case 'reset':
        chats=initial();cycle=tab=skin=tone=sort=0;period=60;changed=-1;active=null;
        page='list';reposition();choosePause(matchMedia('(prefers-reduced-motion: reduce)').matches);note('');break;
    }
    render();
  }
  document.addEventListener('click',e=>{
    const b=e.target.closest('button');if(!b)return;
    if(b.id==='dismiss'){hideDetails(true);return;}
    if(['health','receipt','feedback'].includes(b.dataset.do)){showPane(b.dataset.do);return;}
    if(/^vote[0-3]$/.test(b.dataset.do)){
      const i=Number(b.dataset.do.slice(-1)),chat=paneData.chat;
      chat.vote=chat.vote===i?null:i;
      for(const vote of $('facts').querySelectorAll('button'))vote.setAttribute('aria-pressed',vote.dataset.do==='vote'+chat.vote);
      return;
    }
    if(/^info\d$|^summary$/.test(b.dataset.do)){showDetails(b.dataset.do,b);return;}
    if(b.id==='toggle'||b.id==='grip'){hideDetails();expand(compact||!!side);return;}
    if(b.id==='scope'){action('all');return;}
    action(b.dataset.do||b.id);
  });
  document.addEventListener('keydown',e=>{
    if(e.key==='Escape'){if(!details.hidden)hideDetails(true);else if(side)expand();else if(tab||page==='detail')action('all');else expand(compact);}
  });
  drag.addEventListener('pointerdown',e=>{
    if(e.button!==0||e.target.closest('button'))return;
    const m=meter.getBoundingClientRect();
    pointer={id:e.pointerId,x:e.clientX,y:e.clientY,dx:e.clientX-m.left,dy:e.clientY-m.top};
    drag.setPointerCapture(e.pointerId);
  });
  window.addEventListener('pointermove',e=>{
    if(!pointer||e.pointerId!==pointer.id)return;
    if(Math.hypot(e.clientX-pointer.x,e.clientY-pointer.y)>4)pointer.dragged=true;
    if(pointer.dragged){
      hideDetails();
      const box=stage.getBoundingClientRect();
      move(e.clientX-pointer.dx-box.left,e.clientY-pointer.dy-box.top);
    }
  });
  window.addEventListener('pointerup',e=>{
    if(!pointer||e.pointerId!==pointer.id)return;
    const rect=meter.getBoundingClientRect();
    if(!pointer.dragged){if(compact)expand();else showDetails('summary',$('wave'));}
    else if(rect.left<12||rect.right>innerWidth-12)dock(e.clientX<innerWidth/2?-1:1);
    pointer=null;
  });
  drag.addEventListener('lostpointercapture',()=>pointer=null);
  window.addEventListener('resize',()=>{if(side)dock(side);else if(position)move(position.x,position.y);fitDetails();});
  setup();render();
  function followHash(){
    const code=location.hash.slice(1);
    if(ids.includes(code))action('tab'+ids.indexOf(code));
    if(code==='route')action(code);
    if(code==='compact'){hideDetails();expand(false);}
    if(code==='info')showDetails('info0',$('stack').firstElementChild);
    if(code==='avatars')action('skin2');
  }
  window.addEventListener('hashchange',followHash);followHash();
  setInterval(()=>{if(!paused&&!document.hidden)step();},1000);
})();

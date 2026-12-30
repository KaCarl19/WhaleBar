// A deterministic coastal desktop wallpaper. Redraw only when the page changes size.
(() => {
  const canvas=document.getElementById('coast'), ctx=canvas.getContext('2d');
  let seed=41;
  const random=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296);
  function draw(){
    seed=41;
    const w=canvas.clientWidth,h=canvas.clientHeight,d=Math.min(devicePixelRatio,1.5);
    canvas.width=Math.round(w*d);canvas.height=Math.round(h*d);ctx.scale(d,d);
    const mobile=w<=800, y=h*(mobile?.68:.702), x=w*(mobile?.22:.506), rad=Math.min(w*.068,h*.091);
    function fill(colors,top,bottom){
      const gr=ctx.createLinearGradient(0,top,0,bottom);
      colors.forEach(([s,c])=>gr.addColorStop(s,c));ctx.fillStyle=gr;ctx.fillRect(0,top,w,bottom-top);
    }
    function path(points,color){
      ctx.fillStyle=color;ctx.beginPath();for(const [a,b] of points)ctx.lineTo(a,b);ctx.closePath();ctx.fill();
    }
    function circle(a,b,r,color){ctx.beginPath();ctx.arc(a,b,r,0,Math.PI*2);ctx.fillStyle=color;ctx.fill();}
    fill([[0,'#9ecfea'],[.39,'#cee7f1'],[.72,'#faecde'],[.95,'#ffd2ab'],[1,'#ffb885']],0,y+1);
    const glow=ctx.createRadialGradient(x,y-rad,0,x,y-rad,w*.34);
    glow.addColorStop(0,'#fff5bbd9');glow.addColorStop(1,'#ffdfb200');
    ctx.fillStyle=glow;ctx.fillRect(0,0,w,y);
    circle(x,y-rad*.85,rad,'#fff9d7');
    for(let j=0;j<65;j++){
      const cx=random()*w,cy=(.28+.7*random())*y,l=(.018+.155*random())*w;
      path([[cx-l,cy],[cx-.11*l,cy-h*.005*random()],[cx+l*.54,cy-.4],[cx,cy+1.1]],'#fffffc42');
    }
    // Sculpt the headlands at three depths. Nearest ridges carry a fir-tree silhouette.
    function ridge(edge,knots,baseline,color,tree=0){
      const points=[];
      const dx=v=>edge<0?v*w:w-v*w;
      let phase=random()*6;
      for(let j=1;j<knots.length;j++){
        const [a,b]=knots[j-1],[c,d]=knots[j];
        for(let p=a;p<c;p+=1.3/w){
          const t=(p-a)/(c-a);
          phase+=(random()-.5)*.23;
          const noise=(Math.sin(phase+p*75)+Math.cos(p*187+phase)*.45+(random()-.5)*.9)*h*.0034;
          const u=dx(p),v=h*(b+(d-b)*t)+noise;
          points.push([u,v]);
          if(tree&&random()<.28){
            const height=(tree*(1-p/knots.at(-1)[0])+.6)*(.22+random()**2)*h*.001;
            for(let k=0;k<3;k++){
              const z=height*(.082+k*.042);
              path([[u-z,v-height*(.46-.25*k)],[u,v-height*(1-.21*k)],[u+z,v-height*(.46-.25*k)]],color);
            }
          }
        }
      }
      points.push([dx(knots.at(-1)[0]),h*baseline],[dx(0),h*baseline]);path(points,color);
    }
    ridge(-1,[[0,.55],[.065,.587],[.093,.58],[.172,.655],[.235,.645],[.319,.68],[.36,.665],[.473,.709]],.714,'#99aec2');
    ridge(1,[[0,.465],[.095,.58],[.139,.553],[.21,.572],[.33,.684],[.4,.648],[.49,.705]],.71,'#8a9fba');
    ridge(-1,[[0,.594],[.083,.643],[.139,.641],[.22,.685],[.258,.663],[.415,.715]],.724,'#6789a6',5);
    ridge(1,[[0,.558],[.063,.586],[.133,.666],[.258,.638],[.39,.714]],.731,'#547598',6);
    fill([[0,'#f7cda7'],[.075,'#aec9ce'],[.24,'#71a9bf'],[.6,'#306887'],[1,'#113852']],y,h);
    for(let j=0;j<2000;j++){
      const dist=random(),yy=y+(h-y)*dist,a=random()*w,near=Math.abs(x-a)<(random()+.2)*rad*(dist+.7);
      const len=(1+dist*3)*(.1+random()*w*.009);
      ctx.fillStyle=near?'rgba(255,242,194,'+(.08+(1-dist)*random()*.73)+')':(random()<.52?'#e4faff32':'#255a7c24');
      ctx.fillRect(a,yy,len,.55+random()*1.3);
    }
    ridge(-1,[[0,.607],[.049,.645],[.105,.691],[.135,.697],[.181,.727],[.263,.745]],.749,'#365e7d',17);
    ridge(1,[[0,.58],[.057,.66],[.095,.674],[.203,.735],[.294,.755]],.759,'#304f6e',20);
    function sail(a,b,k){
      ctx.save();ctx.translate(a,b);ctx.scale(k,k);
      path([[-19,-4],[20,-5],[13,0],[-13,0]],'#19455a');
      path([[0,-44],[0,-7],[-15,-7]],'#fff4d6');
      path([[2,-39],[14,-9],[2,-7]],'#ffbb8f');
      ctx.fillStyle='#eef8ff80';ctx.fillRect(-28,2,60,.8);ctx.restore();
    }
    sail(w*.326,h*.762,Math.max(.5,h/920));sail(w*.365,h*.734,Math.max(.25,h/1950));
    ridge(-1,[[0,.667],[.023,.692],[.074,.75],[.117,.773],[.18,.8],[.21,.84],[.31,.874]],.88,'#19425b',49);
    ridge(1,[[0,.649],[.045,.704],[.075,.764],[.117,.784],[.188,.84],[.252,.853]],.857,'#163d54',57);
    ridge(-1,[[0,.77],[.054,.84],[.084,.858],[.11,.917],[.216,.968],[.3,1.03]],1.04,'#103145',86);
    ridge(1,[[0,.743],[.06,.835],[.125,.887],[.201,.966],[.32,1.02]],1.04,'#0b3044',95);
    for(const [px,py,f] of [[.488,.33,1],[.461,.353,.64],[.524,.289,.68],[.441,.37,.45]]){
      const cx=px*w,cy=py*h,q=f*w*.008;
      ctx.beginPath();ctx.moveTo(cx-q,cy-.5*q);
      ctx.quadraticCurveTo(cx-.34*q,cy-.49*q,cx,cy);
      ctx.quadraticCurveTo(cx+.42*q,cy-.63*q,cx+q,cy-.58*q);
      ctx.strokeStyle='#285574b5';ctx.lineWidth=1.4*f;ctx.stroke();
    }
  }
  new ResizeObserver(draw).observe(canvas);
})();

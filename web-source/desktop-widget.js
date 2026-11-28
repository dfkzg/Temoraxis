(function(){
'use strict';
const read=(key,fallback)=>{try{return JSON.parse(localStorage.getItem(key))??fallback;}catch(_){return fallback;}};
function project(tasks,date){
 const weekday=new Date(date+'T12:00:00').getDay()||7;
 return tasks.filter(t=>t&&!t.deleted).flatMap(task=>{
  const recurring=['daily','weekly'].includes(task.repeat),start=task.date||(task.createdAt||'').slice(0,10);
  if(recurring){if(start&&date<start)return [];const days=Array.isArray(task.repeatDays)&&task.repeatDays.length?task.repeatDays.map(Number):[new Date((task.date||date)+'T12:00:00').getDay()||7];if(task.repeat==='weekly'&&!days.includes(weekday))return [];}
  else if(task.date!==date)return [];
  let status=recurring?(task.occurrences?.[date]?.status||(['done','missed'].includes(task.status)&&task.date===date?task.status:'todo')):(task.status||'todo');
  if(['todo','waiting'].includes(status)&&Date.now()>new Date(date+'T'+(task.time||'23:59')+':00').getTime())status='missed';
  return [{id:task.id,title:String(task.title||''),time:task.time||'',date,status}];
 }).sort((a,b)=>(a.time||'99:99').localeCompare(b.time||'99:99')||a.title.localeCompare(b.title,'ru'));
}
window.PlannerDesktopWidgetModel={project};
let previous=null;
function render(){
 const now=new Date(),date=now.getFullYear()+'-'+String(now.getMonth()+1).padStart(2,'0')+'-'+String(now.getDate()).padStart(2,'0');
 const theme=read('planner_theme','dark');document.documentElement.dataset.theme=['dark','light','space'].includes(theme)?theme:'dark';
 document.getElementById('date').textContent=now.toLocaleDateString('ru-RU',{weekday:'long',day:'numeric',month:'long'});
 const tasks=project(read('planner_tasks_v1',[]),date),entries=read('planner_special_dates_v1',[]),signature=JSON.stringify([date,theme,tasks,entries]);if(signature===previous)return;previous=signature;
 const list=document.getElementById('tasks');list.replaceChildren();
 for(const task of tasks){const button=document.createElement('button');button.type='button';if(task.status==='done')button.className='done';const mark=document.createElement('span');mark.className='mark';mark.textContent=task.status==='done'?'✓':task.status==='missed'?'!':'○';const body=document.createElement('span'),title=document.createElement('span');title.className='title';title.textContent=task.title;body.appendChild(title);if(task.time){const time=document.createElement('span');time.className='time';time.textContent=task.time;body.appendChild(time);}button.append(mark,body);button.onclick=()=>window.chrome?.webview?.postMessage({type:'widget.open',id:task.id,date:task.date});list.appendChild(button);}
 const specials=document.getElementById('specials');specials.replaceChildren();for(const entry of entries){if(!entry||(entry.repeat==='yearly'?!(date>=entry.date&&date.slice(5)===entry.date.slice(5)):entry.date!==date))continue;const item=document.createElement('div');item.className='special';item.textContent=String(entry.name||'');specials.appendChild(item);}
 document.getElementById('status').textContent=tasks.length?'Нажмите задачу, чтобы открыть её в планёре.':'На сегодня задач нет.';
}
window.addEventListener('storage',render);window.addEventListener('pageshow',render);setInterval(render,3000);render();
})();

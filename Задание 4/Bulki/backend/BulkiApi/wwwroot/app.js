const $=s=>document.querySelector(s), main=$('main'),modal=$('dialog'), panel=$('section')
let user='',products=[],cart={},timer
const esc=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('"','&quot;')
const roles={admin:'Администратор',manager:'Менеджер',client:'Покупатель'}
function notice(s){
 clearTimeout(timer)
 $('#message').textContent=s
 timer=setTimeout(()=>$('#message').textContent='',4000)
}
async function api(path,data,method='POST'){
 const r=await fetch('/api/'+path,data?{method,headers:{'Content-Type':'application/json'},body:JSON.stringify(data)}:{})
 const result=await r.json().catch(()=>null)
 if(!r.ok){
  let msg=typeof result==='string'?result:'Ошибка запроса. Проверьте данные и права доступа'
  if(modal.open) $('.error').textContent=msg
  else notice(msg)
  throw Error(msg)
 }
 return result
}
function popup(title,body,submit){
 panel.innerHTML='<h2>'+title+'</h2><form>'+body+'<div role="alert" class="error"></div></form>'
 $('form').onsubmit=e=>{e.preventDefault();submit?.(Object.fromEntries(new FormData(e.target)))}
 modal.showModal()
}
async function init(){
 const me=await api('me')
 user=me.user
 document.body.classList.toggle('manager',user==='manager')
 document.body.classList.toggle('staff', user==='manager'||user==='admin')
 $('#db').textContent=me.database
 $('#account').textContent=roles[user]||'Войти'
 $('#account').onclick=()=>user?popup(roles[user],'<button>Выйти</button>',async()=>{await api('logout',{});location.reload()}):login()
 await catalog()
}
function login(next){
 popup('Вход','<label>Логин<input name="login" required autocomplete="username"></label><label>Пароль<input type="password" name="password" required autocomplete="current-password"></label><button class="red">Войти</button>',async d=>{
 await api('login',d);modal.close();await init();next?.()
 })
}
async function catalog(){
 products=await api('products')
 main.innerHTML=`<div class="hero"><h1>Каталог выпечки</h1><p>Самовывоз каждый день с 08:00 до 20:00</p></div>
 <div class="row">${user==='admin'?'<button class="red" onclick="edit()">+ Добавить товар</button>':''}</div>
 <div class="tools"><input type="search" placeholder="Поиск по названию" id="query"><select id="category" aria-label="Категория"><option value="">Все категории</option><option>Хлеб</option><option>Слойки</option><option>Сдоба</option></select>
 <input id="low" placeholder="От ₽" type="number"><input id="high" placeholder="До ₽" type="number"><select id="sort" aria-label="Сортировка"><option value="0">По умолчанию</option><option value="1">Сначала дешевле</option><option value="-1">Сначала дороже</option></select></div>
 <p id="warning"></p><div class="grid"></div>`
 $('.tools').oninput=filter
 filter()
}
function filter(){
 let q=$('#query').value.toLowerCase().trim(),c=$('#category').value,a=+$('#low').value,b=+($('#high').value||Infinity)
 let err=a<0||b<0?'Цена не может быть отрицательной':a>b?'Минимальная цена выше максимальной':''
 $('#warning').textContent=err
 let rows=products.filter(p=>p[1].toLowerCase().includes(q)&&(!c||p[2]===c)&&p[3]>=a&&p[3]<=b)
 rows.sort((a,b)=>(a[3]-b[3])*$('#sort').value)
 $('.grid').innerHTML=err?'':rows.map(([id,name,cat,price,g])=>{
 const photo=id<=6?id-1:({Хлеб:4,Сдоба:1,Слойки:0})[cat]
 return `<article><div class="photo" style="background-position:${photo%3*50}% ${photo>2?100:0}%"></div>
 <h3>${esc(name)}</h3><small>${cat} · ${g} г</small><div class="row"><b>${price} ₽</b>${user==='admin'?'<button class="edit" onclick="edit('+id+')">Изменить</button>':'<button onclick="add('+id+',1)">+ В корзину</button>'}</div></article>`
 }).join('')||'Ничего не найдено'
}
function edit(id=0){
 const [,title,category,price,grams]=products.find(p=>p[0]===id)||[0,'','Хлеб','','']
 popup(id?'Изменить товар':'Новый товар',`<label>Название<input name="title" maxlength="60" required value="${esc(title)}"></label><label>Категория<select name="category">${['Хлеб','Сдоба','Слойки'].map(c=>'<option '+(c===category?'selected':'')+'>'+c+'</option>').join('')}</select></label>
 <label>Цена, ₽<input required type="number" name="price" value="${price}"></label><label>Вес, г<input required type="number" name="grams" value="${grams}"></label><button class="red">Сохранить</button>`,d=>{
 if(+d.price<1||+d.price>100000)return $('.error').textContent='Введите цену от 1 до 100 000 ₽'
 popup('Сохранить товар?',`<p>${esc(d.title)} · ${d.grams} г · ${d.price} ₽</p><button class="red">Подтвердить</button>`,async()=>{
 await api('products',{...d,id,grams:+d.grams,price:+d.price});modal.close();await catalog();notice(id?'Товар изменён':'Товар добавлен')
 })
 })
}
function add(id,n){
 cart[id]=Math.min(99,(cart[id]||0)+n)
 if(!cart[id])delete cart[id]
 $('#count').textContent=Object.values(cart).reduce((a,b)=>a+b,0)
 if(modal.open)basket();else notice('Добавлено в корзину')
}
function basket(){
 let sum=0
 const lines=products.filter(p=>cart[p[0]]).map(([id,name,,price])=>{
 sum+=price*cart[id]
 return `<div class="line">${esc(name)}<div><button type="button" onclick="add(${id},-1)">−</button> ${cart[id]} <button type="button" onclick="add(${id},1)">+</button></div><b>${price*cart[id]} ₽</b></div>`
 }).join('')
 let d=new Date();d.setDate(d.getDate()+1);d.setMinutes(-d.getTimezoneOffset())
 const slot=$('[name=pickup]')?.value||d.toISOString().slice(0,10)+'T10:00'
 const method=$('[name=method]')?.value
 popup('Корзина',sum?lines+`<h3>Итого ${sum} ₽</h3><label>Самовывоз · 08:00–19:45, шаг 15 минут<input type="datetime-local" step="900" required name="pickup" value="${slot}"></label>
 <label>Оплата при получении<select name="method"><option>Карта</option><option>Наличные</option></select></label><button class="red">${user?'Оформить заказ':'Войти для заказа'}</button>`:'Корзина пока пуста',async d=>{
 if(!user)return login(()=>user==='client'?basket():modal.close())
 const id=await api('orders',{...d,items:cart})
 cart={};$('#count').textContent=0
 popup('Заказ №'+id,`<p>Ждём вас ${d.pickup.replace('T',' в ')}. К оплате ${sum} ₽.</p><button class="dark">Мои заказы</button>`,()=>{modal.close();orders()})
 })
 if(sum&&method)$('[name=method]').value=method
}
async function orders(){
 if(!user)return login(orders)
 let rows=await api('orders'), stages=['Новый','В работе','Готов','Выдан']
 main.innerHTML='<h2>Заказы</h2>'+[...new Set(rows.map(r=>r[0]))].map(id=>{
 let items=rows.filter(r=>r[0]===id),[,name,time,state,method]=items[0]
 return `<aside><div class="row"><h3>№${id} · ${esc(name)}</h3><strong>${state}</strong></div>
 <p>${items.map(r=>esc(r[5])+' × '+r[6]).join(', ')} · ${items.reduce((s,r)=>s+r[6]*r[7],0)} ₽ · ${method}</p>
 <div class="row">Самовывоз ${time.replace('T',' ')}${user!=='client'&&state!=='Выдан'?`<button class="reschedule" onclick="moveOrder(${id},'${time}','${state}')">Перенести</button><button class="dark" onclick="update(${id},'${time}','${stages[stages.indexOf(state)+1]}')">→ ${stages[stages.indexOf(state)+1]}</button>`:''}</div></aside>`
 }).join('')
}
function moveOrder(id,time,state){
 popup('Перенос №'+id,`<label>Новое время<input type="datetime-local" step="900" name="pickup" required value="${time}"></label><button>Сохранить</button>`,d=>update(id,d.pickup,state))
}
async function update(id,pickup,stage){
 await api('orders/'+id,{pickup,stage},'PUT');modal.close();orders()
}
init()

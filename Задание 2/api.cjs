// Проверка API на локальном сервере. Снимки содержат реальные ответы браузера.
const {chromium}=require('playwright')
const fs=require('node:fs')
const assert=require('node:assert/strict')
const base='http://localhost:5187'
const passwords=Object.fromEntries(fs.readFileSync('Sql.local','utf8').trim().split(/\r?\n/).map(x=>x.split(' ')))
async function run(){
 const browser=await chromium.launch({channel:'chrome'})
 try{
  const page=await browser.newPage({viewport:{width:840,height:240}})
  async function capture(path,title){
   const response=await page.goto(base+path)
   assert.equal(response.status(),200)
   await page.screenshot({path:'Задание 2/скриншоты/'+title+'.png',fullPage:true})
   return response
  }
  assert.match(await (await capture('/db-check','01 Подключение')).text(),/BulkiMarket/)
  const search=await (await capture('/products?search='+encodeURIComponent('с'),'02 Поиск')).json()
  assert(search.length>=2 && search.every(p=>p.title.toLowerCase().includes('с')))
  const sorted=await (await capture('/products?sort=asc','03 Сортировка')).json()
  assert(sorted.length>=6 && sorted.every((p,i)=>!i||p.price>=sorted[i-1].price))
  const auth=await page.request.post(base+'/api/login',{data:{login:'client',password:passwords.client}})
  assert(auth.ok())
  assert.equal((await (await capture('/api/me','04 Вход')).json()).user,'client')
  assert.equal((await page.request.get(base+'/products?minPrice=200&maxPrice=100')).status(),400)
  console.log('Подключение, поиск, сортировка, вход, диапазон цен — успешно')
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1})

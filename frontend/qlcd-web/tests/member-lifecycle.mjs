import assert from 'node:assert/strict';
import { spawn } from 'node:child_process';
import { randomUUID, randomBytes } from 'node:crypto';
import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises';
import { createServer, request } from 'node:http';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import AxeBuilder from '@axe-core/playwright';
import { nextFixtureTotp } from './totp-fixture.mjs';
const root=fileURLToPath(new URL('../../../',import.meta.url)), frontend=fileURLToPath(new URL('../',import.meta.url));
const storage=await mkdtemp(join(tmpdir(),'qlcd-lifecycle-')), output=join(root,'artifacts/member-lifecycle');
const children=[], report={ flows:[], screens:[], errors:[], accessibility:[] };
let browser, ingress, failurePage;
try {
  await mkdir(output,{recursive:true});
  const activation=randomBytes(16).toString('hex');
  const api=await start('dotnet',[process.env.QLCD_TEST_API_DLL || join(root,'backend/QLCD.Api/bin/Debug/net10.0/QLCD.Api.dll'),'--urls','http://127.0.0.1:0'],root,{
    ASPNETCORE_ENVIRONMENT:'Testing',DOTNET_ENVIRONMENT:'Testing',Data__UseInMemory:'true',Bootstrap__OnDevelopmentStart:'true',
    Bootstrap__Username:'qlcd_admin',Bootstrap__Password:'123456aA@',Bootstrap__ActivationCode:activation,Security__CredentialResetAccountId:randomUUID(),Storage__Root:storage,Storage__MalwareScannerHost:''
  },/Now listening on: (http:\/\/127\.0\.0\.1:\d+)/);
  const port=await availablePort(), web=`http://127.0.0.1:${port}`;
  await start(process.execPath,['node_modules/next/dist/bin/next','start','--hostname','127.0.0.1','--port',String(port)],frontend,{},/Ready in/);
  ingress=createServer((incoming,outgoing)=>{const upstream=new URL(incoming.url,incoming.url.startsWith('/api/v1/')?api:web);const proxy=request(upstream,{method:incoming.method,headers:incoming.headers},response=>{outgoing.writeHead(response.statusCode,response.headers);response.pipe(outgoing);});proxy.on('error',()=>outgoing.end());incoming.pipe(proxy);});
  const origin=`http://127.0.0.1:${await listen(ingress)}`;
  browser=await chromium.launch({executablePath:process.env.QLCD_CHROMIUM_PATH});
  async function newActor(username,code) {
    const context=await browser.newContext({baseURL:origin,reducedMotion:'reduce'});
    async function get(path,status=200) {const response=await context.request.get('/api/v1'+path);assert.equal(response.status(),status,path+" "+await response.text());return response.json();}
    async function post(path,data,status=200) {const csrf=await get('/auth/csrf');const response=await context.request.post('/api/v1'+path,{headers:{'X-CSRF-Token':csrf.token},data});assert.equal(response.status(),status,path+' '+await response.text());return response.status()===204?null:response.json();}
    await post('/auth/login',{username,password:'123456aA@',activationCode:code});
    const setup=(await post('/auth/authenticator/setup',{})).data, otp=await nextFixtureTotp(setup.key,-1);
    await post('/auth/authenticator/confirm',{setup:setup.setup,code:otp.code});
    const page=await context.newPage();page.on('pageerror',error=>report.errors.push(error.message));
    return {context,page,get,post};
  }
  const admin=await newActor('qlcd_admin',activation);
  const blocks=(await admin.get('/management-blocks')).data;
  const rootId=(await admin.post('/union-units',{tenDonVi:'CĐCS tổng hợp',loaiToChuc:'CDCS',maKhoi:blocks[0].id})).data;
  const sourceId=(await admin.post('/union-units',{tenDonVi:'Tổ nguồn tổng hợp',loaiToChuc:'TO_CD_TRUC_THUOC_CDCS',maParent:rootId,maKhoi:blocks[0].id})).data;
  const targetId=(await admin.post('/union-units',{tenDonVi:'Tổ đích tổng hợp',loaiToChuc:'TO_CD_TRUC_THUOC_CDCS',maParent:rootId,maKhoi:blocks[0].id})).data;
  const accounts=(await admin.get('/accounts')).data;
  async function unitActor(id) {const account=accounts.find(a=>a.organizationId===id);const code=(await admin.post(`/accounts/${account.id}/activate`,{identityVerified:true})).data.activationCode;return newActor(account.username,code);}
  const source=await unitActor(sourceId), approver=await unitActor(rootId), target=await unitActor(targetId);
  const memberId=(await admin.post('/union-members',{trinhDoHocVan:'Đại học',hoTen:'Đoàn viên biến động tổng hợp',ngaySinh:'1990-01-01',gioiTinh:1,soCCCD:'000000009901',maNhanVien:'LIFECYCLE01',loaiCanBo:'SiQuan',maToCongDoan:sourceId,ngayVaoCongDoan:'2025-01-01',vaiTro:'ToTruong'})).data;
  failurePage=source.page;
  const options=await source.get('/member-changes/destinations');
  assert.ok(options.data.some(u=>u.id===targetId),'Target must be available in directory');
  await approver.post('/finance',{donViId:sourceId,doanVienId:memberId,loaiGiaoDich:'THU_DOAN_PHI',soTien:100000,nguoiGiaoDich:'Đoàn viên tổng hợp',ngayGiaoDich:'2026-11-27'});
  await source.page.goto('/members');
  const row=source.page.getByRole('row').filter({hasText:'LIFECYCLE01'});
  await row.getByRole('button',{name:/Đề nghị biến động/}).click();
  const form=source.page.getByRole('dialog',{name:'Lập đề nghị biến động',exact:true});
  await form.getByRole('combobox',{name:/Đơn vị đề nghị chuyển đến/}).selectOption(targetId);
  await form.getByLabel('Lý do *',{exact:true}).fill('Đề nghị chuyển nội bộ tổng hợp');
  await form.locator('input[type=file]').setInputFiles({name:'lifecycle-fixture.pdf',mimeType:'application/pdf',buffer:Buffer.from('%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n%%EOF\n')});
  await form.getByRole('link',{name:'lifecycle-fixture.pdf',exact:true}).waitFor();
  await form.getByRole('button',{name:'Lưu đề nghị',exact:true}).click();await form.waitFor({state:'hidden'});
  const requestId=(await source.get('/member-changes')).data.items[0].id;
  await target.get('/member-changes/'+requestId,404);
  async function action(actor,label) {
    failurePage=actor.page;
    await actor.page.goto('/member-changes?request='+requestId);
    const detail=actor.page.getByRole('dialog',{name:'Chi tiết đề nghị biến động',exact:true});
    await detail.getByRole('button',{name:label,exact:true}).click();
    const confirm=actor.page.getByRole('dialog',{name:'Xác nhận xử lý đề nghị',exact:true});
    const [result]=await Promise.all([actor.page.waitForResponse(response=>response.url().includes('/member-changes/'+requestId+'/') && response.request().method()==='POST'),confirm.getByRole('button',{name:'Xác nhận',exact:true}).click()]);
    assert.equal(result.status(),200,label+' '+await result.text());
    await confirm.waitFor({state:'hidden'});
  }
  await action(source,'Gửi phê duyệt');
  assert.equal((await source.get('/union-members/'+memberId)).data.maToCongDoan,sourceId);
  const before=(await approver.get('/member-changes/report')).data;
  assert.equal(before.active,1);assert.equal(before.pendingTransfer,1);
  await action(approver,'Phê duyệt');
  assert.equal((await source.get('/union-members/'+memberId)).data.maToCongDoan,sourceId);
  await target.get('/union-members/'+memberId,403);
  const pending=(await target.get('/member-changes/'+requestId)).data.item;
  await action(target,'Đồng ý tiếp nhận');
  const received=(await target.get('/union-members/'+memberId)).data;
  assert.equal(received.maToCongDoan,targetId);assert.equal(received.id,memberId);assert.equal(received.vaiTro,'DoanVien');
  await source.get('/union-members/'+memberId,403);
  await target.post(`/member-changes/${requestId}/Receive`,{version:pending.version});
  assert.equal((await target.get('/union-members/'+memberId)).data.lichSuBienDong.filter(e=>e.loaiBienDong==='ChuyenSinhHoat').length,1);
  const after=(await approver.get('/member-changes/report')).data;
  assert.equal(after.active,1);assert.equal(after.pendingTransfer,0);assert.equal(after.completed,1);
  report.flows.push('Real source draft/submit, central approval, destination reception, preserved member ID, unchanged counts while pending, role ended, old scope revoked, idempotent reception');
  const notes=await target.get('/member-changes/notifications');assert.ok(notes.unreadCount>0);await target.post(`/member-changes/notifications/${notes.data[0].id}/read`,{});
  const history=await target.get(`/member-changes/members/${memberId}/records?module=Finance`);
  assert.equal(history.data[0].sourceUnitId,sourceId);
  report.flows.push('Durable scoped notifications/read state, PDF, and personal history retains original unit');
  for(const [width,height] of [[360,640],[390,844],[768,1024],[1024,768],[1280,720],[1440,900],[1920,1080]]) {
    await target.page.setViewportSize({width,height});
    const overflow=await target.page.evaluate(()=>document.documentElement.scrollWidth-innerWidth);assert.ok(overflow<=1);
    await target.page.screenshot({path:join(output,`request-${width}.png`)});report.screens.push({width,height,overflow});
  }
  const axe=await new AxeBuilder({page:target.page}).withTags(['wcag2a','wcag2aa','wcag21aa','wcag22aa']).analyze();report.accessibility=axe.violations.map(v=>({id:v.id,targets:v.nodes.map(n=>n.target)}));
  assert.deepEqual(report.accessibility,[]);assert.deepEqual(report.errors,[]);
  console.log('Member lifecycle HTTP + browser: passed, '+report.screens.length+' responsive views.');
} catch(error) {
  if(failurePage && !failurePage.isClosed()) await failurePage.screenshot({path:join(output,'failure.png')}).catch(()=>{});
  throw error;
} finally {
  await writeFile(join(output,'report.json'),JSON.stringify(report,null,2));await browser?.close();ingress?.close();
  await Promise.all(children.map(child=>new Promise(done=>{if(child.exitCode!==null||child.signalCode!==null)return done();child.once('exit',done);child.kill();})));
  await rm(storage,{recursive:true,force:true});
}
function listen(server){return new Promise(done=>server.listen(0,'127.0.0.1',()=>done(server.address().port)));}
async function availablePort(){const socket=createServer();const port=await listen(socket);await new Promise(done=>socket.close(done));return port;}
async function start(command,args,cwd,env,ready){const child=spawn(command,args,{cwd,env:{...process.env,...env}});children.push(child);let logs='';child.stdout.on('data',chunk=>{logs+=chunk;});child.stderr.on('data',chunk=>{logs+=chunk;});for(let count=0;count<160;count++){const match=logs.match(ready);if(match)return match[1];if(child.exitCode!==null)break;await new Promise(done=>setTimeout(done,250));}throw Error('Fixture server did not start: '+logs.slice(-1500));}

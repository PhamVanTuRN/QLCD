"use client";
import { useCallback, useState } from "react";
import api from "@/lib/api";
import { useResource } from "@/lib/use-resource";
import DataTable from "@/components/DataTable";
import ListPager from "@/components/ListPager";
import TableText from "@/components/TableText";
import LoadState from "@/components/LoadState";
import { useAuth } from "@/lib/auth-context";
type RecordRow = { id: string; sourceUnitName: string; recordedAtUtc: string; summary: string; amount?: number };
export default function MemberHistoricalRecords({ memberId }: {memberId: string}) {
  const {user}=useAuth(); const [open,setOpen]=useState(false);
  if(user?.role==="ADMIN") return null;
  return <details className="panel p-4" onToggle={event=>setOpen(event.currentTarget.open)}><summary className="cursor-pointer font-semibold">Lịch sử nghiệp vụ cá nhân được phép xem</summary>
    {open && <History memberId={memberId} />}</details>;
}
function History({memberId}:{memberId:string}) {
  const [module,setModule]=useState("Finance"),[page,setPage]=useState(1);
  const read=useCallback(async(signal:AbortSignal)=>(await api.get<{data:RecordRow[];hasMore:boolean}>(`/member-changes/members/${memberId}/records`,{signal,params:{module,page}})).data,[memberId,module,page]);
  const resource=useResource(read);
  return <div className="mt-4 space-y-3"><p className="text-sm text-copy">Chỉ đọc; đơn vị phát sinh và quyền sửa chứng từ giữ nguyên.</p><label className="block space-y-1 text-sm"><span>Loại lịch sử</span><select className="min-h-11 rounded-lg border border-edge bg-surface px-3" value={module} onChange={event=>{setModule(event.target.value);setPage(1);}}>
    {Object.entries({Finance:"Đoàn phí và tài chính",Welfare:"Phúc lợi",Initiatives:"Sáng kiến",Emulations:"Thi đua, khen thưởng"}).map(([value,label])=><option value={value} key={value}>{label}</option>)}
  </select></label><DataTable label="Bảng lịch sử nghiệp vụ cá nhân" footer={<ListPager page={page} hasMore={resource.data?.hasMore??false} loading={resource.loading} onChange={setPage} />}><table className="w-full border-collapse text-left text-sm"><thead><tr>{["Thời gian ghi nhận","Đơn vị phát sinh","Nội dung","Giá trị"].map(label=><th scope="col" className="p-3" key={label}>{label}</th>)}</tr></thead><tbody className="divide-y divide-line">{resource.loading||resource.error?<tr><td colSpan={4}><LoadState loading={resource.loading} retry={resource.reload} /></td></tr>:!resource.data?.data.length?<tr><td colSpan={4} className="p-4">Chưa có bản ghi được phép xem.</td></tr>:resource.data.data.map(row=><tr key={row.id}><td className="p-3 font-mono">{new Date(row.recordedAtUtc).toLocaleDateString("vi-VN")}</td><td className="p-3"><TableText text={row.sourceUnitName} /></td><td className="p-3"><TableText text={row.summary} /></td><td className="p-3 font-mono">{row.amount?.toLocaleString("vi-VN")??"—"}</td></tr>)}</tbody></table></DataTable></div>;
}

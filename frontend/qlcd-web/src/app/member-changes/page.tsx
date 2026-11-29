"use client";

import Link from "next/link";
import { useCallback, useState } from "react";
import { useSearchParams } from "next/navigation";
import DataTable from "@/components/DataTable";
import TableText from "@/components/TableText";
import ListPager from "@/components/ListPager";
import LoadState from "@/components/LoadState";
import FormDialog from "@/components/FormDialog";
import MemberChangeForm, { changeKinds, changeStates } from "@/components/MemberChangeForm";
import { useResource } from "@/lib/use-resource";
import api from "@/lib/api";
import { apiMessage, actMemberChange, getMemberChangeNotifications, getMemberChangeReport, readMemberChangeNotification,
  type MemberChangeDto, type MemberChangeDetail } from "@/lib/api";

const actions: Record<string,string> = { Create: "Lập đề nghị", Edit: "Chỉnh sửa bản nháp", Submit: "Gửi phê duyệt", Approve: "Phê duyệt", Reject: "Không phê duyệt", Return: "Yêu cầu bổ sung", Receive: "Đồng ý tiếp nhận", RejectReception: "Từ chối tiếp nhận", Cancel: "Hủy đề nghị" };
const format = (value?: string | null) => value ? new Date(value).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" }) : "—";
const control = "min-h-11 rounded-lg border border-edge bg-surface px-3 py-2 text-sm";
type Result = { items: MemberChangeDto[]; totalCount: number; page: number; pageSize: number; counts: { state: string; count: number }[] };
export default function MemberChangesPage() {
  const params = useSearchParams();
  const [page, setPage] = useState(1), [search, setSearch] = useState(""), [state, setState] = useState(""), [view, setView] = useState("all");
  const [selected, setSelected] = useState<string | null>(params.get("request"));
  const [editing, setEditing] = useState<MemberChangeDto | null | undefined>();
  const [operation, setOperation] = useState(""), [comment, setComment] = useState(""), [busy, setBusy] = useState(false), [error, setError] = useState("");
  const read = useCallback(async (signal: AbortSignal) => (await api.get<{ data: Result }>("/member-changes", { signal, params: { page, search, state: state || undefined, view, memberId: params.get("memberId") || undefined } })).data.data, [page, search, state, view, params]);
  const list = useResource(read, search ? 200 : 0);
  const readDetail = useCallback(async (signal: AbortSignal) => selected ? (await api.get<{data: MemberChangeDetail}>(`/member-changes/${selected}`, { signal })).data.data : null, [selected]);
  const detail = useResource(readDetail);
  const report = useResource(getMemberChangeReport);
  const [notificationPage, setNotificationPage] = useState(1);
  const readNotifications = useCallback((signal: AbortSignal) => getMemberChangeNotifications(notificationPage, signal), [notificationPage]);
  const notifications = useResource(readNotifications);
  function refresh() { list.reload(); detail.reload(); report.reload(); notifications.reload(); }
  async function execute(event: React.FormEvent) {
    event.preventDefault(); if (busy || !detail.data) return; setBusy(true); setError("");
    try { await actMemberChange(detail.data.item.id, operation, detail.data.item.version, comment); setOperation(""); refresh(); }
    catch (err) { setError(apiMessage(err, "Không thể xử lý đề nghị.")); }
    finally { setBusy(false); }
  }
  async function openNotification(id: string, requestId: string) {
    try { await readMemberChangeNotification(id); setSelected(requestId); notifications.reload(); }
    catch (err) { setError(apiMessage(err, "Không thể mở thông báo.")); }
  }
  const item = detail.data?.item;
  return <div className="space-y-5">
    <header className="flex flex-wrap items-start justify-between gap-3"><div><h1 className="text-2xl font-bold text-ink">Biến động thành viên</h1>
      <p className="mt-1 text-sm text-copy">Công đoàn · Đề nghị → Phê duyệt → Tiếp nhận. Quân số giữ nguyên khi đang xử lý.</p></div>
      <button type="button" className="min-h-11 rounded-lg bg-brand px-4 text-sm font-semibold text-white" onClick={() => setEditing(null)}>Lập đề nghị</button></header>
    {error && !operation && <p role="alert" className="text-danger">{error}</p>}
    {report.loading || report.error ? <LoadState loading={report.loading} retry={report.reload} /> : <dl className="grid gap-3 sm:grid-cols-3 xl:grid-cols-6">
      {[["Đang sinh hoạt",report.data?.active],["Ngừng sinh hoạt",report.data?.inactive],["Đang chuyển",report.data?.pendingTransfer],["Chờ phê duyệt",report.data?.pendingApproval],["Chờ tiếp nhận",report.data?.pendingReception],["Hoàn thành",report.data?.completed]].map(([label,value]) => <div className="panel p-4" key={label}><dt className="text-sm text-copy">{label}</dt><dd className="mt-2 text-2xl font-semibold tabular-nums">{value ?? 0}</dd></div>)}
    </dl>}
    <div className="panel flex flex-wrap gap-3 p-4">
      <label className="min-w-0 flex-1 space-y-1 text-sm"><span className="block">Tìm thành viên / lý do</span><input className={`${control} w-full`} maxLength={100} value={search} onChange={e => { setSearch(e.target.value); setPage(1); }} /></label>
      <label className="space-y-1 text-sm"><span className="block">Nhóm đề nghị</span><select className={control} value={view} onChange={e => { setView(e.target.value); setPage(1); }}>
        {[["all","Trong phạm vi"],["sent","Tôi đã lập"],["approval","Chờ tôi phê duyệt"],["reception","Chờ tiếp nhận"],["overdue","Quá hạn xử lý"]].map(([value,label]) => <option key={value} value={value}>{label}</option>)}
      </select></label>
      <label className="space-y-1 text-sm"><span className="block">Trạng thái đề nghị</span><select className={control} value={state} onChange={e => { setState(e.target.value); setPage(1); }}><option value="">Tất cả trạng thái</option>{Object.entries(changeStates).map(([value,label]) => <option key={value} value={value}>{label}</option>)}</select></label>
    </div>
    <section className="panel"><DataTable label="Bảng biến động thành viên" footer={<ListPager page={page} totalCount={list.data?.totalCount} pageSize={list.data?.pageSize} hasMore={page * 50 < (list.data?.totalCount ?? 0)} loading={list.loading} onChange={setPage} />}>
      <table className="w-full border-collapse text-left text-sm"><thead><tr>{["Thành viên","Loại biến động","Đơn vị nguồn","Đơn vị đích","Trạng thái","Ngày dự kiến","Thao tác"].map(label => <th key={label} scope="col" className="p-3">{label}</th>)}</tr></thead><tbody className="divide-y divide-line">
        {list.loading || list.error ? <tr><td colSpan={7}><LoadState loading={list.loading} retry={list.reload} /></td></tr> : !list.data?.items.length ? <tr><td colSpan={7} className="p-8 text-center text-muted">Chưa có đề nghị phù hợp.</td></tr> : list.data.items.map(row => <tr key={row.id}>
          <td className="p-3"><TableText text={row.memberName} /><p className="text-xs text-muted">{row.memberCode}</p></td><td className="p-3">{changeKinds[row.kind]}</td><td className="p-3"><TableText text={row.sourceUnitName} /></td><td className="p-3"><TableText text={row.destinationUnitName} /></td><td className="p-3"><span className="rounded bg-brand-soft px-2 py-1 text-xs text-brand">{changeStates[row.state]}</span></td><td className="p-3">{row.proposedDate?.slice(0,10) ?? "—"}</td><td className="p-3"><button type="button" className={control} onClick={() => { setSelected(row.id); setError(""); }}>Xem đề nghị</button></td>
        </tr>)}
      </tbody></table>
    </DataTable></section>
    <section className="panel space-y-3 p-4"><h2 className="text-lg font-semibold">Thông báo ({notifications.data?.unreadCount ?? 0} chưa đọc)</h2>
      {notifications.loading || notifications.error ? <LoadState loading={notifications.loading} retry={notifications.reload} /> : !notifications.data?.data.length ? <p className="text-sm text-muted">Chưa có thông báo trong phạm vi.</p> : <ul className="divide-y divide-line">{notifications.data.data.map(n => <li key={n.id} className="py-2"><button type="button" className="text-left text-sm text-brand underline" onClick={() => void openNotification(n.id,n.requestId)}>{n.readAtUtc ? "Đã đọc" : "Chưa đọc"} · {n.event.startsWith("Overdue") ? "Đề nghị quá hạn xử lý" : changeStates[n.event.split(":")[0]] ?? "Đề nghị đã cập nhật"} · {format(n.createdDate)}</button></li>)}</ul>}
      <ListPager page={notificationPage} hasMore={notifications.data?.hasMore ?? false} loading={notifications.loading} onChange={setNotificationPage} />
    </section>
    {selected && <FormDialog label="Chi tiết đề nghị biến động" wide busy={busy} onClose={() => { setSelected(null); setError(""); }}>
      {detail.loading || detail.error || !item ? <LoadState loading={detail.loading} retry={detail.reload} /> : <div className="space-y-4 text-sm"><h2 className="text-xl font-semibold">{item.memberName} · {item.memberCode}</h2>
        <p>{changeKinds[item.kind]} · <strong>{changeStates[item.state]}</strong></p>
        <dl className="grid gap-3 sm:grid-cols-2">{[["Đơn vị nguồn",item.sourceUnitName],["Đơn vị đích",item.destinationUnitName],["Ngày dự kiến",item.proposedDate?.slice(0,10)],["Có hiệu lực",format(item.effectiveAtUtc)],["Lý do",item.reason],["Diễn giải",item.description],["Ghi chú",item.note],["Người lập",item.createdByName ?? item.createdByAccountId],["Người phê duyệt",item.approvedByName ?? item.approvedByAccountId],["Người tiếp nhận",item.receivedByName ?? item.receivedByAccountId]].map(([label,value]) => <div className="min-w-0" key={label}><dt className="font-semibold">{label}</dt><dd className="break-words text-copy">{value || "—"}</dd></div>)}</dl>
        {item.evidenceFileId && <a className="inline-block text-brand underline" target="_blank" rel="noopener noreferrer" href={`/api/v1/evidence-files/download/${item.evidenceFileId}`}>Tải minh chứng PDF</a>}
        <h3 className="font-semibold">Lịch sử xử lý</h3><ol className="max-h-64 space-y-3 overflow-auto rounded-lg bg-soft p-3">{detail.data?.timeline.map(event => <li key={event.id}><p>{format(event.occurredAtUtc)} · {actions[event.action] ?? event.action} · {changeStates[event.state]}</p><p className="break-words">{event.comment}</p><p className="text-xs text-muted">Người thực hiện: {event.actorName ?? event.actorAccountId}</p></li>)}</ol>
        <div className="flex flex-wrap gap-2">{detail.data?.actions.includes("Edit") && <button type="button" className={control} onClick={() => setEditing(item)}>Sửa bản nháp</button>}{detail.data?.actions.filter(a => a !== "Edit").map(a => <button key={a} type="button" className={control} onClick={() => { setOperation(a); setComment(""); setError(""); }}>{actions[a]}</button>)}</div>
        <Link className="inline-block text-brand underline" href={`/members/${item.memberId}`}>Mở hồ sơ theo quyền hiện tại</Link>
      </div>}
    </FormDialog>}
    {editing !== undefined && <MemberChangeForm initial={editing ?? undefined} onClose={() => setEditing(undefined)} onSaved={id => { setEditing(undefined); setSelected(id); refresh(); }} />}
    {operation && item && <FormDialog label="Xác nhận xử lý đề nghị" busy={busy} onClose={() => setOperation("")}><h2 className="text-lg font-semibold">{actions[operation]}</h2>
      <p className="text-sm text-copy">{operation === "Receive" ? "Tiếp nhận thành công sẽ đổi đơn vị sinh hoạt, kết thúc chức vụ cũ và cập nhật quân số. Không gán quyền tại đơn vị mới." : "Kiểm tra nội dung đề nghị trước khi xác nhận. Hồ sơ chỉ thay đổi khi quy trình hoàn tất."}</p>
      <form onSubmit={execute} className="space-y-4 text-sm"><label className="block space-y-1"><span>Ý kiến xử lý { ["Reject","Return","RejectReception","Cancel"].includes(operation) ? "*" : ""}</span><textarea disabled={busy} required={["Reject","Return","RejectReception","Cancel"].includes(operation)} maxLength={1000} value={comment} onChange={e => setComment(e.target.value)} className={`${control} w-full`} /></label>
        {error && <p role="alert" className="text-danger">{error}</p>}<div className="flex flex-wrap justify-end gap-3"><button type="button" disabled={busy} className={control} onClick={() => setOperation("")}>Hủy</button><button type="submit" disabled={busy} className="min-h-11 rounded-lg bg-brand px-4 font-semibold text-white disabled:opacity-50">{busy ? "Đang xử lý…" : "Xác nhận"}</button></div>
      </form>
    </FormDialog>}
  </div>;
}

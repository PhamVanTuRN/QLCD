"use client";

import { useCallback, useState } from "react";
import FormDialog from "@/components/FormDialog";
import MemberSelect from "@/components/MemberSelect";
import EvidenceUpload from "@/components/EvidenceUpload";
import ListPager from "@/components/ListPager";
import LoadState from "@/components/LoadState";
import { useResource } from "@/lib/use-resource";
import { apiMessage, getMemberChangeDestinations, saveMemberChange, type MemberChangeDto, type MemberChangeKind } from "@/lib/api";

export const changeKinds: Record<MemberChangeKind, string> = { InternalTransfer: "Chuyển sinh hoạt nội bộ", Suspend: "Ngừng sinh hoạt", Restore: "Khôi phục sinh hoạt", TransferOut: "Chuyển ra ngoài hệ thống" };
export const changeStates: Record<string, string> = { Draft: "Bản nháp", PendingApproval: "Chờ phê duyệt", PendingReception: "Chờ tiếp nhận", Completed: "Đã hoàn thành", Returned: "Yêu cầu bổ sung", Rejected: "Không phê duyệt", ReceptionRejected: "Từ chối tiếp nhận", Cancelled: "Đã hủy" };
const field = "min-h-11 w-full rounded-lg border border-edge bg-surface px-3 py-2";
export default function MemberChangeForm({ initial, member, onClose, onSaved }: {
  initial?: MemberChangeDto; member?: { id: string; hoTen: string; maToCongDoan: string };
  onClose: () => void; onSaved: (id: string) => void;
}) {
  const [memberId, setMemberId] = useState(initial?.memberId ?? member?.id ?? "");
  const [source, setSource] = useState(initial?.sourceUnitId ?? member?.maToCongDoan ?? "");
  const [kind, setKind] = useState<MemberChangeKind>(initial?.kind ?? "InternalTransfer");
  const [destination, setDestination] = useState(initial?.destinationUnitId ?? "");
  const [reason, setReason] = useState(initial?.reason ?? "");
  const [description, setDescription] = useState(initial?.description ?? "");
  const [note, setNote] = useState(initial?.note ?? "");
  const [date, setDate] = useState(initial?.proposedDate?.slice(0,10) ?? "");
  const [fileId, setFileId] = useState(initial?.evidenceFileId ?? "");
  const [busy, setBusy] = useState(false), [error, setError] = useState("");
  const [search, setSearch] = useState(""), [page, setPage] = useState(1);
  const read = useCallback((signal: AbortSignal) => getMemberChangeDestinations(search, page, signal), [search, page]);
  const { data: targets, error: targetError, loading, reload } = useResource(read, search ? 200 : 0);
  const needsTarget = kind === "InternalTransfer" || kind === "Restore";
  async function submit(event: React.FormEvent) {
    event.preventDefault(); if (busy) return; setBusy(true); setError("");
    try {
      const id = await saveMemberChange({ memberId, kind, destinationUnitId: needsTarget ? destination : null,
        reason, description, note, proposedDate: date || null, evidenceFileId: fileId || null, version: initial?.version }, initial?.id);
      onSaved(id);
    } catch (err) { setError(apiMessage(err, "Không thể lưu đề nghị.")); }
    finally { setBusy(false); }
  }
  return <FormDialog label={initial ? "Sửa đề nghị biến động" : "Lập đề nghị biến động"} onClose={onClose} busy={busy} wide>
    <h2 className="text-xl font-semibold">{initial ? "Sửa đề nghị" : "Lập đề nghị biến động"}</h2>
    <p className="text-sm text-copy">Lưu bản nháp chưa thay đổi hồ sơ hoặc quân số. Gửi đề nghị từ trang chi tiết để cấp trên phê duyệt.</p>
    <form onSubmit={submit} className="space-y-4 text-sm"><fieldset disabled={busy} className="min-w-0 space-y-4">
      {initial || member ? <p className="break-words font-semibold">{initial?.memberName ?? member?.hoTen}</p> : <MemberSelect required value={memberId} onChange={(id, organization) => { setMemberId(id); setSource(organization ?? ""); setFileId(""); }} />}
      <label className="block space-y-1"><span>Loại biến động</span><select className={field} value={kind} onChange={e => { setKind(e.target.value as MemberChangeKind); setDestination(""); }}>
        {Object.entries(changeKinds).map(([value,label]) => <option value={value} key={value}>{label}</option>)}
      </select></label>
      {needsTarget && <div className="space-y-2 rounded-lg border border-line p-3">
        <label className="block space-y-1"><span>Tìm đơn vị tiếp nhận</span><input maxLength={100} className={field} value={search} onChange={e => { setSearch(e.target.value); setPage(1); }} /></label>
        {targetError ? <LoadState retry={reload} /> : <label className="block space-y-1"><span>Đơn vị đề nghị chuyển đến *</span>
          <select required className={field} value={destination} onChange={e => setDestination(e.target.value)}>
            <option value="">Chọn đơn vị</option>
            {destination && !targets?.data.some(u => u.id === destination) && <option value={destination}>{initial?.destinationUnitName ?? "Đơn vị đã chọn"}</option>}
            {targets?.data.filter(u => kind === "Restore" || u.id !== source).map(u => <option key={u.id} value={u.id}>{u.tenDonVi}</option>)}
          </select></label>}
        <ListPager page={page} hasMore={targets?.hasMore ?? false} loading={loading} onChange={setPage} />
      </div>}
      <label className="block space-y-1"><span>Lý do *</span><textarea required maxLength={500} rows={3} className={field} value={reason} onChange={e => setReason(e.target.value)} /></label>
      <label className="block space-y-1"><span>Nội dung diễn giải</span><textarea maxLength={2000} rows={3} className={field} value={description} onChange={e => setDescription(e.target.value)} /></label>
      <label className="block space-y-1"><span>Ngày dự kiến</span><input type="date" className={field} value={date} onChange={e => setDate(e.target.value)} /></label>
      <p className="text-xs text-muted">Thời điểm hiệu lực là lúc hoàn tất xử lý; ngày dự kiến không làm thay đổi quân số trước thời hạn.</p>
      <label className="block space-y-1"><span>Ghi chú</span><textarea maxLength={500} className={field} value={note} onChange={e => setNote(e.target.value)} /></label>
      {initial?.evidenceFileId ? <p>Đề nghị đã có minh chứng. Giữ tệp đã gắn khi sửa nội dung.</p> : source && <EvidenceUpload moduleName="MemberChanges" organizationId={source} fileId={fileId} onChange={id => setFileId(id ?? "")} />}
      {error && <p role="alert" className="text-danger">{error}</p>}
      <div className="flex flex-wrap justify-end gap-3"><button type="button" onClick={onClose} className="min-h-11 rounded-lg border border-edge px-4">Hủy</button>
        <button type="submit" disabled={!memberId || !reason.trim() || (needsTarget && !destination)} className="min-h-11 rounded-lg bg-brand px-4 font-semibold text-white disabled:opacity-50">{busy ? "Đang lưu…" : "Lưu đề nghị"}</button></div>
    </fieldset></form>
  </FormDialog>;
}

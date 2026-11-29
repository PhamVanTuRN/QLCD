---
name: member-lifecycle-management
description: Phát triển hoặc sửa biến động thành viên QLCD, chuyển/ngừng/khôi phục sinh hoạt, phê duyệt, tiếp nhận, báo cáo quân số và dữ liệu lịch sử.
---

# Quy trình biến động

Đọc [MEMBER_LIFECYCLE](../../../docs/business/MEMBER_LIFECYCLE.md), chọn phần state machine, ma trận quyền, sở hữu dữ liệu hoặc migration liên quan. Adapter Union hiện hành chưa phải mô hình Nhân sự/Tư cách thành viên đa tổ chức; không nhân bản hồ sơ hoặc tự mở nghiệp vụ gia nhập/kết thúc tổ chức khác.

Dùng MemberChangeService và các handler/query hiện có. Lấy nguồn/actor từ server, validate state + Version + scope cả nguồn và đích. Tiếp nhận chỉ sau phê duyệt và chỉ bên đích có quyền. Không đổi MaToCongDoan/TrangThai qua form metadata hay API chuyển tức thời. Giữ adapter v1 nhưng không cho bypass quy trình.

Giữ hồ sơ/quân số khi chờ. Hoàn tất cùng transaction với period, kết thúc chức vụ, lịch sử, audit và thông báo. Giữ khóa theo member và unique request/period mở trên SQL; kiểm idempotency tiếp nhận. Không chuyển quyền tài khoản, không sửa đơn vị phát sinh của chứng từ, không dựng lịch sử có ngày bắt đầu giả.

Tái sử dụng DataTable/ListPager/TableText/FormDialog/MemberSelect/EvidenceUpload. Khi sửa luồng, chạy MemberChangeTests, SQL cô lập cho race/rollback và nâng schema cũ, test:member-lifecycle, các smoke hồi quy bị ảnh hưởng và UI Quality Gate. Ghi lệnh/kết quả thật trong TASK_TRACKER; không coi mock/InMemory là kiểm chứng SQL hoặc đa tổ chức. Migration môi trường thật phải có phê duyệt.

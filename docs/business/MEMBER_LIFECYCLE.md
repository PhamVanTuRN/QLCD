# Biến động thành viên và chuyển sinh hoạt

Áp dụng cho adapter Công đoàn của QLCD. `/member-changes` quản lý đề nghị; `/members` và `/members/[id]` tiếp tục là hồ sơ hiện tại. [Thiết kế giao diện](../DESIGN_SYSTEM.md) · [Kiểm thử](../TESTING.md)

## Phạm vi và khả năng mở rộng

Hệ thống hiện có `DoanViens`, chưa có mô hình Nhân sự + Tư cách thành viên đa tổ chức. Giai đoạn này giữ ID/unique CCCD và mã nhân viên hiện có; không tạo bản sao hồ sơ khi chuyển. `OrganizationKind=Union` là adapter duy nhất được bật và được check constraint bảo vệ. Không tạo bản ghi Đoàn Thanh niên/Hội Phụ nữ giả vào bảng Công đoàn, không tự kết thúc tư cách ở tổ chức khác.

Đã triển khai chuyển nội bộ, ngừng sinh hoạt, khôi phục cùng/khác đơn vị và chuyển ra ngoài. Tiếp nhận người bên ngoài tiếp tục theo chức năng thêm hồ sơ hiện có; chưa chuyển chức năng kết nạp thành quy trình phê duyệt mới. Tham gia thêm tổ chức, chuyển giữa tổ chức và phê duyệt thay đổi thông tin quan trọng khác cần quy định riêng. Chưa xác lập tư cách thành viên mới khi chưa có chính sách gia nhập/kết thúc được duyệt.

Trước khi mở adapter khác phải tách Nhân sự duy nhất khỏi tư cách thành viên, đối chiếu CCCD/mã nhân viên có kiểm soát, cấu hình cây/phê duyệt riêng và quyền giám sát Cơ quan Chính trị. Không cấp quyền sửa/phê duyệt cho cơ quan này bằng suy đoán. Các ca một người tham gia ba tổ chức và cách chia sẻ lịch sử giữa ba tổ chức chưa được tuyên bố hỗ trợ.

## Trạng thái và quyền xử lý

| Trạng thái | Thao tác hợp lệ | Người có quyền |
| --- | --- | --- |
| Draft / Returned | Sửa, gửi, hủy | Staff trong phạm vi đơn vị nguồn |
| PendingApproval | Phê duyệt, không phê duyệt, trả lại | CDCS có phạm vi nguồn |
| PendingApproval | Hủy | Staff trong phạm vi nguồn |
| PendingReception | Tiếp nhận / từ chối tiếp nhận | Tài khoản đơn vị đích hoặc CDBP quản lý đơn vị đích |
| PendingReception | Hủy hiệu lực phê duyệt | CDCS có phạm vi nguồn |
| Completed / Rejected / ReceptionRejected / Cancelled | Chỉ xem theo quyền | Phạm vi nguồn; đích được xem sau khi có phê duyệt |

ADMIN quản lý kỹ thuật và xem toàn hệ thống, không mặc nhiên phê duyệt hoặc tiếp nhận. TOCD được lập đề nghị cho thành viên trong tổ. CDCS là cấp duyệt adapter Union theo role/phạm vi, không theo Username. CDBP tiếp nhận cho tổ con theo phạm vi đang được giao, không tiếp nhận cho tổ ngoài phạm vi. Trước PendingReception đơn vị đích không được đọc đề nghị. Hồ sơ đích trước hoàn tất chỉ gồm tên/mã, đơn vị, lý do, minh chứng và timeline đề nghị; API hồ sơ đầy đủ vẫn kiểm phạm vi hiện tại.

Luồng có tiếp nhận: Draft → PendingApproval → PendingReception → Completed. Khôi phục cùng đơn vị giữ phân bổ cũ, kể cả hồ sơ CĐBP cũ đã có tổ con; không áp điều kiện kết nạp mới để buộc chuyển hồ sơ. Ngừng sinh hoạt, chuyển ra ngoài và khôi phục cùng đơn vị: Draft → PendingApproval → Completed. Returned cho sửa/gửi lại. Phải nhập ý kiến khi trả lại, từ chối hoặc hủy. Yêu cầu đã gửi không được sửa trực tiếp; yêu cầu đã duyệt muốn đổi nội dung phải hủy và lập lại. Completed không được sửa/xóa/đảo trạng thái. Tiếp nhận lặp lại bởi đúng bên đích trả thành công mà không ghi thêm lịch sử.

Ngày dự kiến chỉ là điều kiện không hoàn tất trước ngày đó (UTC). Ngày hiệu lực luôn là lúc hoàn tất thành công, không hồi tố. Không có tác vụ tự động phê duyệt/tiếp nhận. Trạng thái cũ được ánh xạ: DangSinhHoat/KhoiPhuc là active, TamDung là inactive, ChuyenDi là transferred out; không đổi dữ liệu cũ hàng loạt. Chuyển ra ngoài ghi lịch sử ChuyenSinhHoat với đích null, không ghi RaKhoiCongDoan (chấm dứt tư cách). Thống kê hiện tại/cây được đồng bộ để tính trạng thái KhoiPhuc cũ là đang sinh hoạt, không sửa giá trị lưu hoặc số liệu lịch sử. Dashboard và cây nay cùng tính KhoiPhuc cũ là đang sinh hoạt, thống nhất với báo cáo mới; số liệu hiện tại của nhóm này có thể tăng, không sửa bản ghi hoặc báo cáo đã chốt.

## Dữ liệu, quân số và đồng thời

Tiếp nhận mới giữ ngày sinh bắt buộc và kiểm đủ 18 tuổi, cùng đơn vị tiếp nhận/ngày vào Công đoàn bắt buộc; không tạo nhân sự chưa có tư cách bằng biểu mẫu này. Bắt buộc thêm CCCD, họ tên, giới tính chọn rõ ràng và học vấn ở UI/backend. Mã nhân viên tùy chọn, không phải khóa hồ sơ: null/rỗng được lưu null; mã có giá trị tối đa 20 ký tự và duy nhất. Tham chiếu nghiệp vụ vẫn dùng GUID thành viên. Các luồng chuyển và lịch sử phải đọc được hồ sơ không mã; không tạo mã giả hoặc sửa dữ liệu cũ hàng loạt.

- Nguồn và định danh thành viên lấy từ server. Một yêu cầu mở trên mỗi thành viên, kể cả nháp và trả lại; terminal mới giải phóng xung đột. Bản nháp được hủy thay vì xóa để giữ lịch sử.
- PendingApproval/PendingReception không đổi `MaToCongDoan`, `TrangThai`, chức vụ hoặc quân số. Đang chuyển là tập con active. Khi tiếp nhận, cùng ID chuyển về đích; ngừng/ra ngoài đổi trạng thái sau phê duyệt. Khôi phục ở đơn vị khác vẫn chờ tiếp nhận.
- Hoàn tất dùng transaction Serializable trên SQL Server, khóa ứng dụng theo member ID trong transaction, GUID Version làm optimistic concurrency và unique filtered index cho yêu cầu mở/giai đoạn đang mở. Kiểm lại trạng thái nguồn/đích và vị trí thành viên trước ghi. Thất bại rollback hồ sơ, yêu cầu, giai đoạn, chức vụ, lịch sử, audit và thông báo.
- Kết thúc chức vụ Công đoàn cũ được ghi vào `MemberOfficeHistorys`, trả vai trò hồ sơ về DoanVien; không cấp chức vụ đích. Tài khoản phần mềm độc lập, không chuyển quyền quản trị hoặc đơn vị tài khoản.
- `MembershipPeriods` dùng thời điểm bắt đầu/kết thúc UTC; không cho mở chồng lấn. Với hồ sơ cũ chưa có giai đoạn, chỉ ghi nguồn có bắt đầu null (không biết) khi kết thúc quan sát được; không tạo ngày gia nhập giả. Không backfill toàn bộ hồ sơ cũ.
- Báo cáo hiện tại đọc trạng thái/đơn vị hiện tại. Báo cáo asOf chỉ đếm giai đoạn có bắt đầu đã biết và trả cờ thiếu lịch sử; không suy diễn quá khứ từ vị trí hiện tại. Số người duy nhất và số tư cách hiện bằng nhau trong adapter Union; chưa cộng ba tổ chức.
- Không sửa DonViId của tài chính, phúc lợi, thi đua, sáng kiến, hoạt động hoặc chứng từ lịch sử. Người quản lý hiện tại được đọc 50 biến động cá nhân mới nhất sau khi qua kiểm quyền hồ sơ. Đơn vị mới có endpoint lịch sử cá nhân chỉ đọc cho các bản ghi liên kết thành viên; quyền sửa và tải PDF lịch sử vẫn kiểm riêng theo đơn vị phát sinh. Không suy diễn tham gia hoạt động khi chưa có dữ liệu người tham gia.

## API và tương thích

| API v1 | Nội dung |
| --- | --- |
| GET /member-changes | Phân trang, tìm kiếm, state, view all/sent/approval/reception/overdue, memberId; lọc quyền trước tổng/phân trang |
| GET /member-changes/{id} | DTO tối thiểu, timeline, actions do backend quyết định |
| POST /member-changes | Lưu nháp; không nhận nguồn hoặc người lập từ client |
| PUT /member-changes/{id} | Sửa nháp/trả lại với Version hiện hành |
| POST /member-changes/{id}/{action} | Submit/Approve/Reject/Return/Receive/RejectReception/Cancel với Version và ý kiến |
| GET /member-changes/destinations | Lookup tối thiểu tên/ID các đơn vị tiếp nhận đang hoạt động toàn Union; không mở quyền đọc hồ sơ ngoài scope |
| GET /member-changes/notifications | Hộp thư cá nhân, unreadCount, phân trang; chỉ bản ghi còn trong quyền xem |
| POST /member-changes/notifications/{id}/read | Chỉ người nhận đánh dấu đã đọc |
| GET /member-changes/report?asOf=... | Quân số hiện tại hoặc giai đoạn lịch sử đã biết |
| GET /member-changes/members/{id}/records?module=... | Finance/Welfare/Initiatives/Emulations của cá nhân; chỉ người quản lý hiện tại, chỉ đọc |

API `POST /union-members/{id}/transfer` giữ route/input/envelope bool v1, bổ sung workflowState/statusUrl, nhưng **nay gửi PendingApproval, không chuyển ngay**. Đây là thay đổi nghiệp vụ có chủ đích theo yêu cầu mới: client phải theo dõi đề nghị, không coi HTTP 200 là đã đổi đơn vị. Cập nhật smoke/assertion cũ tương ứng. API sửa hồ sơ giữ DTO nhưng từ chối đổi TrangThai; dùng đề nghị thay thế. Không cung cấp cờ bỏ qua phê duyệt cho client cũ.

Minh chứng dùng EvidenceLinks, PDF và kiểm quyền hiện có. Tệp được gắn từ khi lưu nháp để không hết hạn pending trong lúc chờ; không thay tệp đã gắn bằng cập nhật thông thường, hủy/lập lại khi cần thay. Không đưa thông tin cá nhân vào thông báo. Inbox bền vững ghi cùng transaction, đọc sau commit; worker nội bộ quét quá hạn mỗi 15 phút, cấu hình `MemberChanges:DueDays` (mặc định 7, 1–365), một nhắc quá hạn mỗi yêu cầu/người nhận. Không gửi email hoặc dịch vụ ngoài.

Chưa có quyền Export độc lập được phê duyệt; không thêm xuất hàng loạt thông tin cá nhân. Giữ nguyên chức năng xuất/báo cáo hiện có. Cần quyết định nghiệp vụ trước khi mở xuất lịch sử chi tiết.

## Migration và phục hồi

Migration `20261126232448_MemberChangeWorkflow` thêm năm bảng yêu cầu/sự kiện/giai đoạn/chức vụ/thông báo cùng FK, index, check constraint; đồng bộ token trạng thái/vai trò hồ sơ. Không đổi/xóa hồ sơ, đơn vị hoặc chứng từ cũ, không tự tạo giai đoạn lịch sử. SQL triển khai vẫn cần phê duyệt và backup/restore rehearsal theo [SECURITY](../SECURITY.md). Chỉ áp migration trên database fixture trong lượt phát triển.

Khi rollback trước khi có nghiệp vụ mới, có thể quay artifact cũ theo runbook sau khi đối chiếu schema. Khi đã có yêu cầu/giai đoạn mới, ưu tiên bản vá tiến; không chạy Down làm mất lịch sử. Phục hồi SQL/tệp vào bản sao cô lập từ backup đồng bộ và đối soát trước cutover. Không tự động sửa SQL để hoàn tất hay đảo ngược chuyển sinh hoạt.

## Kiểm thử nghiệm thu

`MemberChangeTests` kiểm luồng, role/scope, trạng thái, đích ngừng/cùng nguồn, xung đột, Version, từ chối/trả lại/hủy, ngừng/khôi phục, quân số và sở hữu dữ liệu. Với `QLCD_TEST_LIFECYCLE_SQL_CONNECTION`, mỗi ca tạo database `QLCD_Test_Lifecycle_*` riêng, migrate và dọn riêng; có ca hai context tiếp nhận đồng thời, lỗi sau SaveChanges phải rollback, schema trống/cũ và chạy migration lặp. Không dùng database triển khai làm fixture.

`npm run test:member-lifecycle` chạy API Testing InMemory + Next production riêng, TOTP và CSRF thật cho nguồn/cấp duyệt/đích, thao tác trình duyệt phê duyệt và tiếp nhận, kiểm scope cũ/mới, thông báo, quân số, idempotency, viewport và axe. `test:ui` và `test:browser` giữ hồi quy các trang/component hiện có. Kết quả thực tế, ca bỏ qua và giới hạn nằm tại [TASK_TRACKER](../TASK_TRACKER.md).

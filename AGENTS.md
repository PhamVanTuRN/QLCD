# Phát triển QLCD

QLCD là hệ thống quản lý công đoàn cho Bệnh viện Trung ương Quân đội 108. Frontend Next.js App Router nằm ở `frontend/qlcd-web`. Backend ASP.NET Core nằm ở `backend` và chia thành Api, Application, Domain, Infrastructure, Shared cùng QLCD.Tests. SQL Server là provider môi trường triển khai. [Tổng quan hiện hành](docs/PROJECT_OVERVIEW.md)

## Thay đổi source code

- Xác định phạm vi ảnh hưởng và các chức năng liên quan trước khi sửa. Bảo toàn API, service, component, quyền và thao tác nghiệp vụ đang dùng. Chỉ loại bỏ chức năng khi có yêu cầu rõ ràng.
- Kiểm tra Git và giữ thay đổi đang có. Đọc hướng dẫn con của frontend, sau đó đối chiếu tài liệu Next.js trong dependency đã cài trước khi thay đổi router, layout hoặc proxy.
- Đặt hợp đồng route ở controller, nghiệp vụ và kiểm quyền đối tượng ở handler, schema ở Infrastructure. Dùng DTO hiện có, truyền cancellation token và giữ tương thích API v1. Với thay đổi dữ liệu có nhiều bước, dùng cùng transaction và kiểm tra tính đúng đắn khi thất bại hoặc cập nhật đồng thời.
- Dùng `src/lib/api.ts` cho đường API và CSRF. Truy vấn màn hình có thể dùng `useResource` để hủy request cũ. Giữ trạng thái tải, rỗng, lỗi, và lỗi quyền rõ ràng. Dùng native dialog cho biểu mẫu, label cho trường nhập và giữ focus hiển thị. [Thiết kế giao diện](docs/DESIGN_SYSTEM.md)
- Phân biệt quyền theo chức năng với phạm vi tổ chức. Kiểm tra cả hai ở backend. Giữ tệp minh chứng và dữ liệu cá nhân trong môi trường được phép. Chỉ dùng tài khoản, PDF và hồ sơ tổng hợp khi kiểm thử local. [Kiểm soát bảo mật](docs/security-audit/08-remediation-status.md)
- Khi thay đổi EF model, kể cả concurrency token không sinh DDL, đối chiếu snapshot và chạy `has-pending-model-changes`. Khi thêm migration, thử từ schema trống và schema có dữ liệu cũ tổng hợp. Nêu dữ liệu bị tác động và cách phục hồi. Yêu cầu xác nhận trước khi tác động môi trường triển khai hay dữ liệu thực.

## Kiểm thử và hoàn thành

- Thiết kế bảo mật từ đầu, mặc định từ chối và cấp quyền tối thiểu. Validate DTO tại backend. Lấy danh tính từ phiên đã xác thực và kiểm tra quyền chức năng, đối tượng và phạm vi trước khi đọc hoặc ghi. Giữ TLS, CSRF, 2FA, giới hạn tài nguyên và audit trong các bản sửa lỗi.
- Không đưa bí mật hoặc dữ liệu cá nhân thực vào Git, log, prompt, AI agent hay dịch vụ quét. Dùng cấu hình theo môi trường, dữ liệu tổng hợp và che giá trị trong báo cáo. Chỉ thay đổi môi trường thật theo phạm vi đã được phê duyệt.
- Với tác vụ bảo mật, dùng kỹ năng phù hợp trong danh mục bên dưới. Trước khi bàn giao hoặc phát hành, đối chiếu cổng kiểm tra bảo mật. Ghi lỗi kiểm tra và rủi ro còn mở. Phát hiện Critical hoặc High chưa khắc phục hoặc chưa có chấp nhận rủi ro được phê duyệt sẽ chặn phát hành. [Cổng kiểm tra](docs/security-audit/07-security-checklist.md)

- Đăng nhập thông thường chỉ hiển thị tên đăng nhập và mật khẩu, sau đó yêu cầu OTP. Chỉ hiện và gửi mã kích hoạt khi người dùng chọn thiết lập Authenticator lần đầu hoặc sau Reset 2FA. Ở chế độ thiết lập, gửi tên đăng nhập, mật khẩu và mã kích hoạt cùng lúc, rồi quét QR và xác nhận OTP. Xác minh danh tính qua kênh tin cậy trước khi cấp mã. Khuyến nghị đổi mật khẩu mặc định sau khi hoàn tất lần đầu. Phiên trung gian có hạn và chặn API nghiệp vụ.
- Xác thực sai 5 lần liên tiếp khóa đăng nhập 10 phút theo UTC cho mọi tài khoản, kể cả `qlcd_admin`. Đếm mật khẩu, mã kích hoạt và OTP cùng một bộ đếm SQL, xử lý đồng thời và chỉ xóa đếm sau OTP thành công hoặc khi hết khóa. Dùng thêm giới hạn theo IP và ghi audit sự kiện mà không ghi thông tin xác thực.
- Đổi mật khẩu bắt buộc OTP mới. Mật khẩu mới có 8–128 ký tự, gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt, khác mật khẩu hiện tại và mật khẩu mặc định `123456aA@`. Giữ bộ băm hiện hành.
- Duy trì hai thao tác quản trị bắt buộc Reset mật khẩu và Reset 2FA. Chỉ cấp quyền cho ID đã xác minh và cấu hình của `qlcd_admin` khi tài khoản vẫn có vai trò ADMIN. Quyền theo ID khi đổi tên đăng nhập. Chặn tự đặt lại qua giao diện và API quản trị. Cả hai yêu cầu xác nhận, mật khẩu và OTP mới của người thực hiện, thu hồi phiên đích và ghi audit. Khôi phục bằng mã chỉ thay Authenticator và yêu cầu đăng nhập lại. Giữ các kiểm soát an toàn thông tin khi sửa lỗi. [Kiến trúc xác thực](docs/AUTHENTICATION.md) · [Khôi phục tài khoản](docs/ACCOUNT_RECOVERY.md)

- Kiểm thử chức năng mới và hồi quy các chức năng cũ bị ảnh hưởng. Trước khi giao, chạy backend build và test, HTTP smoke, frontend lint và type check cùng production build. Chạy browser smoke nếu thao tác hoặc giao diện thay đổi.
- Đối chiếu hợp đồng UI → API → handler → SQL. Kiểm tra vai trò, biên dữ liệu, tải lỗi và phân trang khi chúng bị ảnh hưởng. Cập nhật [TASK_TRACKER](docs/TASK_TRACKER.md) bằng kết quả đã quan sát.
- Ghi lệnh, kết quả, quyết định và giới hạn trong báo cáo. Các thay đổi migration, quyền và cấu hình cần cập nhật hướng dẫn vận hành liên quan.

## Kỹ năng theo nhiệm vụ

- Rà soát nhiều module và chốt ưu tiên với [qlcd-project-audit](.agents/skills/qlcd-project-audit/SKILL.md).
- Sửa route, form và API client với [qlcd-frontend](.agents/skills/qlcd-frontend/SKILL.md).
- Sửa nghiệp vụ và hợp đồng API với [qlcd-backend](.agents/skills/qlcd-backend/SKILL.md).
- Cải thiện bố cục và khả năng truy cập với [qlcd-ui-ux](.agents/skills/qlcd-ui-ux/SKILL.md).
- Kiểm tra quyền, phiên và minh chứng với [qlcd-security-review](.agents/skills/qlcd-security-review/SKILL.md).
- Sửa luồng hoặc tích hợp có biên tin cậy với [secure-development](.agents/skills/secure-development/SKILL.md), xử lý dữ liệu cá nhân với [data-protection](.agents/skills/data-protection/SKILL.md), kiểm chứng bảo mật và chuẩn bị phát hành với [security-testing](.agents/skills/security-testing/SKILL.md).
- Đổi truy vấn, index hoặc migration với [qlcd-sql](.agents/skills/qlcd-sql/SKILL.md).
- Cập nhật hoặc chạy kiểm thử với [qlcd-testing](.agents/skills/qlcd-testing/SKILL.md).
- Đánh giá diff và kiểm tra tương thích với [qlcd-code-review](.agents/skills/qlcd-code-review/SKILL.md).

## Chính sách tài khoản và tên đơn vị

Mật khẩu khởi tạo chuẩn là `PasswordHasher.InitialPassword` (`123456aA@`). Reset mật khẩu cho mọi vai trò đích dùng cùng giá trị, bắt buộc đổi trong 24 giờ, giữ MFA/mã khôi phục và trạng thái khóa; reset 2FA giữ nguyên mật khẩu/cờ/hạn đổi mật khẩu. Giao diện quản trị lấy giá trị/thời hạn từ `credentialPolicy` trong GET accounts. Tạo đơn vị giữ nguyên tên nhập; tên đăng nhập mới dùng tiền tố viết tắt cdcs_/cdbp_/tcd_, thay phần tên loại tổ chức ở đầu nếu đã nhập để không lặp; tên hiển thị giữ nguyên. Không đổi đơn vị hay tài khoản cũ khi áp dụng quy tắc tạo mới.

## Vòng đời đơn vị và tài khoản

Không xóa/soft-delete đơn vị và tài khoản khi gỡ khỏi cây. Dùng OrganizationLifecycle: TrangThai=0 cho đơn vị, cờ khóa tài khoản giữ riêng, truy cập hiệu lực bị chặn bởi đơn vị/tổ tiên ngừng. Từ chối CĐCS hoặc đơn vị có bất kỳ con nào kể cả con ngừng/soft-delete; không cascade trạng thái. Khôi phục đơn vị độc lập dùng endpoint riêng, giữ ID/FK, không mở khóa tài khoản; luồng mở khóa có xác thực admin bên dưới được phép phối hợp khôi phục cùng đơn vị. Không dùng Update metadata để thay trạng thái. Legacy IsDeleted chỉ đọc trong quản trị để khôi phục tường minh, không tự backfill dữ liệu. Thu hồi phiên bằng SecurityVersion trong cùng transaction; kiểm tra trạng thái tổ tiên ở login, session và scope.

## Khối quản lý của cây tổ chức

Nguồn chuẩn là KhoiChuyenMons/MaKhoi hiện có; DanhMucDungChung loại KhoiChuyenMon cũ chỉ đọc, không tiếp tục tạo/seed nguồn trùng. Chỉ ADMIN quản lý khối; danh sách dùng chung cho lookup nhưng số đơn vị liên kết toàn hệ thống chỉ ADMIN được đọc. Đơn vị mới bắt buộc chọn khối đang dùng, không tự kế thừa hoặc gán theo tên. Đơn vị cũ null hiển thị Chưa phân khối và được bổ sung tường minh; giữ MaKhoi khi ngừng/khôi phục đơn vị. Ngừng khối cần xác nhận, không xóa FK hoặc thay đơn vị/tài khoản/quyền; không cung cấp DELETE khối. Thống kê và group header dùng phân loại của chính đơn vị, không dùng khối làm node hay phạm vi truy cập.

## Mở khóa có xác thực admin

POST accounts/{id}/unlock yêu cầu checkbox xác nhận, mật khẩu và OTP mới của ADMIN đã hoàn tất MFA; không tự mở ADMIN/self. Trong cùng transaction Serializable, khôi phục chính đơn vị ngừng/ẩn theo ID cũ và mở đúng tài khoản đã chọn, giữ dữ liệu/FK/MaKhoi/mật khẩu/MFA và cờ khóa tài khoản khác. Cha ngừng phải khôi phục riêng trước. Lỗi phải rollback cả đơn vị, tài khoản, OTP và audit. Toggle v1 chỉ cho khóa, không được dùng để mở; cấp mã kích hoạt không được vượt qua đơn vị đang ngừng/ẩn. Khôi phục đơn vị độc lập vẫn không tự mở tài khoản. Mở khóa không đặt lại mật khẩu hoặc gia hạn mã/mật khẩu tạm. Chính sách này thay thế quy tắc cũ “mở khóa không khôi phục đơn vị”; không nới quyền reset mật khẩu/2FA vốn chỉ dành qlcd_admin có ID cấu hình.

## Quy chuẩn UI/UX bắt buộc

Mọi tác vụ giao diện tuân thủ [Design System và UI/UX Quality Gate](docs/DESIGN_SYSTEM.md#quy-chuẩn-bắt-buộc-cho-các-lần-phát-triển-tiếp-theo), [qlcd-ui-ux](.agents/skills/qlcd-ui-ux/SKILL.md) và [ui-ux-standard](.agents/skills/ui-ux-standard/SKILL.md). Các màn hình tương tự dùng cùng cấu trúc và component; tìm và tái sử dụng trước khi tạo mới, không tự tạo phong cách hoặc đổi token chung. Danh sách phải kiểm dữ liệu lớn/nội dung dài, phân trang và hai trục cuộn; dialog/vùng lớn phải cuộn tới đủ nội dung và thao tác. Kiểm responsive, trạng thái tải/rỗng/lỗi và hồi quy tất cả nơi dùng component chung bị sửa. Tác vụ chỉ UI giữ nghiệp vụ/API/quyền/bảo mật. Chưa đạt gate hoặc chưa ghi rõ kiểm thử còn thiếu thì chưa hoàn tất nghiệm thu UI.

## Biến động thành viên

Khi thêm đoàn viên, hồ sơ bắt buộc CCCD, họ tên, giới tính chọn tường minh, trình độ học vấn và ngày sinh để kiểm đủ 18 tuổi khi vào Công đoàn. Đơn vị tiếp nhận và ngày vào Công đoàn là thông tin tư cách thành viên bắt buộc riêng. Mã nhân viên tùy chọn: rỗng/whitespace lưu null, không tự sinh mã; mã có giá trị tối đa 20 ký tự và duy nhất kể cả hồ sơ lưu trữ. Giữ dữ liệu cũ, không backfill học vấn hay mã giả; khi sửa hồ sơ phải bổ sung học vấn nếu thiếu. Giữ quy trình chuyển/ngừng/khôi phục và kiểm phạm vi hiện hành.

Dùng [member-lifecycle-management](.agents/skills/member-lifecycle-management/SKILL.md) và [quy trình/ma trận quyền](docs/business/MEMBER_LIFECYCLE.md) khi sửa thành viên, chuyển/ngừng/khôi phục, phê duyệt, quân số hoặc lịch sử. Một nhân sự có một hồ sơ; tư cách độc lập theo tổ chức (hiện mới bật adapter Union). Biến động quan trọng đi qua phê duyệt; chuyển nội bộ chỉ hoàn tất khi đích tiếp nhận. Không đổi quân số trước hoàn tất, không nhân bản hồ sơ, không đổi đơn vị phát sinh của lịch sử/chứng từ hoặc chuyển quyền tài khoản theo người. Giữ kiểm quyền backend, transaction, idempotency và test race/rollback; không dùng SQL hay API v1 để bỏ qua quy trình. Chính sách này thay hành vi chuyển tức thời cũ.

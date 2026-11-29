# Kiểm thử và hồi quy QLCD

| Kiểm tra | Lệnh hoặc minh chứng |
| --- | --- |
| Backend, mật khẩu và hồi quy nghiệp vụ | `dotnet build backend/QLCD.sln` và `dotnet test backend/QLCD.sln` |
| Phân quyền, kích hoạt, giới hạn phiên, OTP, thu hồi phiên, khôi phục và quản trị | `node tools/test-security-smoke.mjs` sau khi build backend |
| Các thao tác tương tự trên SQL Express cô lập | `node tools/test-security-smoke.mjs --sql-local` |
| Schema mới, nâng dữ liệu cũ, chạy lại và phục hồi | `./tools/test-sql.ps1 -RehearseRestore` |
| Lint và production build | `npm run lint -- --max-warnings 0`, `npm run build`, `npm run typecheck` trong `frontend/qlcd-web` |
| Kích hoạt, tiếp tục QR sau tải lại, đổi mật khẩu, khôi phục, quản trị tài khoản và cây | `npm run test:browser` trong `frontend/qlcd-web` |
| Locked restore, quét secret, SAST, advisory và SBOM | [Workflow bảo mật](../.github/workflows/security.yml) và [cổng phát hành](security-audit/07-security-checklist.md#cổng-kiểm-tra-cho-lần-sửa-hoặc-phát-hành) |

## Fixture và cấu hình local

Dùng dữ liệu tổng hợp, cơ sở dữ liệu riêng và storage thử trên loopback. Để chạy riêng `LoginLockoutTests` hoặc `AuthenticatedUnlockTests` trên SQL Server, cung cấp `QLCD_TEST_LOGIN_SQL_CONNECTION` hoặc `QLCD_TEST_UNLOCK_SQL_CONNECTION` tương ứng, trỏ tới fixture đã chuẩn bị. Các kiểm thử SQL của `ReportQueriesTests` dùng `QLCD_TEST_SQL_CONNECTION`, được `tools/test-sql.ps1` thiết lập cho lượt chạy của script. Với DLL API build ra thư mục riêng, đặt `QLCD_TEST_API_DLL` cho HTTP và browser smoke. Dùng `QLCD_BROWSER_ARTIFACTS` để chọn thư mục ảnh và báo cáo trình duyệt.

## Ca hồi quy cần giữ

- Kiểm tra mã kích hoạt dùng một lần, phiên giới hạn, OTP chống tái sử dụng, tự mở tổng quan sau thiết lập khi được phép và đổi mật khẩu bắt buộc sau reset quản trị. Kiểm tra lỗi thứ năm khóa 10 phút, `Retry-After`, bộ đếm còn hiệu lực sau khi khởi động lại API và chỉ xóa sau khi hoàn tất xác thực hoặc hết khóa.
- Kiểm form đăng nhập mặc định không hiện hoặc gửi mã kích hoạt. Mở bước thiết lập thì đi tới QR; đóng bước này xóa mã đã nhập. Sau khi liên kết, đăng nhập bằng mật khẩu và OTP từ form mặc định.
- Kiểm tra người có ID được cấu hình vẫn thực hiện được cả hai reset sau khi đổi username. Từ chối ADMIN khác, tự reset, OTP sai hoặc đã dùng. Xác nhận Reset mật khẩu giữ Authenticator, Reset 2FA giữ mật khẩu, cả hai thu hồi phiên đích và ghi audit. Kiểm tra hủy hộp thoại, cấp mã, khóa và mở khóa hiện có.
- Trên SQL, thử khôi phục chính đơn vị liên kết khi mở khóa, lỗi giữa transaction và cha ngừng. Dùng hai context để xác nhận cập nhật cũ bị từ chối sau khi đơn vị, trạng thái duyệt hoặc xóa mềm thay đổi. Kiểm tra sự kiện đọc hồ sơ và tải minh chứng chỉ được ghi cho truy cập hợp lệ.

QR trong kiểm thử trình duyệt dùng TOTP sinh từ khóa thử nghiệm. Nghiệm thu trên thiết bị thật gồm quét bằng Google Authenticator và Microsoft Authenticator, dán mã trên điện thoại, thay thiết bị và khôi phục với key ring của môi trường đích. [Bằng chứng đã chạy](TASK_TRACKER.md)

## Cổng chất lượng giao diện

`npm run test:ui` trong frontend chạy Next production trên port loopback ngẫu nhiên và Chromium với API mock chỉ trong Playwright. Không có endpoint seed trong ứng dụng, không kết nối hoặc ghi database. Fixture sinh từng trang cho tổng 0/1/7/20/50/100/500/1.000/10.000 bản ghi; chạy lại tự tạo fixture và đóng process/context sau cùng. Báo cáo và ảnh tổng hợp ở `artifacts/ui-quality/after`; xóa riêng thư mục này để dọn bằng chứng. `node tests/ui-quality.mjs --before` chỉ thu đường cơ sở trên bundle đã build, không dùng thay gate sau sửa.

Bộ này đo giới hạn DOM, phân trang, hai trục cuộn, header sticky, pager ngoài vùng cuộn, overflow, các viewport desktop/mobile, reflow tương đương zoom, trạng thái lỗi/thử lại, dialog và axe. Mock chứng minh hiển thị và tham số request; `test:browser` tiếp tục chứng minh API thật/CSRF/OTP và nghiệp vụ trên InMemory cô lập. Chưa thay thế kiểm SQL, kiểm tải đồng thời, memory profiling hoặc zoom trình duyệt thật. Đặt `QLCD_CHROMIUM_PATH` khi cần Chrome đã cài. CI chạy cả hai bộ và giữ ảnh/báo cáo.

## Kiểm tra hydration của root layout

Sau `npm run build`, chạy `npm run test:hydration` trong frontend; đặt `QLCD_CHROMIUM_PATH` tới Chrome nếu Playwright chưa có browser. Script mở Next production trên cổng loopback riêng, dùng profile Chrome tạm không extension, mock phiên ẩn danh và không truy cập SQL. So sánh class SSR với DOM sau hydration và thao tác mở ô mã kích hoạt; không gửi thông tin đăng nhập.

Để chẩn đoán trên Next development đang chạy: `QLCD_HYDRATION_URL=http://127.0.0.1:3000 npm run test:hydration -- --external-control`. Ca đối chứng dùng init script chỉ trong test để thêm `mdl-js` trước React và yêu cầu xuất hiện cảnh báo hydration; không sửa CSP hay mã ứng dụng. Cảnh báo thuộc tính này chỉ được yêu cầu ở development. Không dùng ca tiêm làm bằng chứng extension cụ thể đã gây lỗi trên máy người dùng.

Nếu chỉ trình duyệt thường báo class lạ: so sánh Network → document → Response với Elements → html; thử profile Guest sạch, rồi bật từng extension để đối chiếu. Đặt DOM breakpoint trên `html` → Break on → Attribute modifications và tải lại trang để xem call stack/nguồn script (kể cả content script); có thể cần chạy lại thao tác gây lỗi nếu breakpoint chưa bắt được thay đổi lúc tải. Ghi URL/ID extension từ stack, không chép token hay dữ liệu phiên. Không thêm `suppressHydrationWarning`, xóa class lạ hoặc dùng effect để che triệu chứng.

## Hồi quy biến động thành viên

`MemberProfileTests` kiểm mã nhân viên null/rỗng/whitespace hoặc có giá trị, trùng mã/CCCD, độ dài, giới tính/học vấn bắt buộc, tuổi và phạm vi tiếp nhận; tạo → đọc/tìm kiếm → sửa và tìm kiếm phúc lợi/sáng kiến khi mã null. `QLCD_TEST_PROFILE_SQL_CONNECTION` phải trỏ SQL kiểm thử được phép tạo/drop database: mỗi ca SQL dùng tên `QLCD_Test_Profile_*` riêng, diễn tập nâng từ MemberChangeWorkflow, giữ mã/ID cũ, migrate lặp/schema trống, nhiều null, unique index và chặn Down khi có null. Không dùng database nghiệp vụ làm fixture. HTTP smoke bổ sung thiếu giới tính/học vấn và mã null; browser smoke tạo/xem/sửa hồ sơ không mã tại CĐBP chưa có tổ, vẫn giữ kiểm tuổi/phạm vi.

`dotnet test backend/QLCD.sln --filter FullyQualifiedName~MemberChangeTests` chạy fixture tổng hợp. Đặt `QLCD_TEST_LIFECYCLE_SQL_CONNECTION` tới SQL Server kiểm thử để toàn bộ nhóm dùng database tên `QLCD_Test_Lifecycle_*` riêng cho từng ca rồi tự dọn; có diễn tập schema trước migration, nâng dữ liệu cũ, áp lặp, hai người tiếp nhận và rollback sau SaveChanges. Không dùng connection của database thật.

`npm run test:member-lifecycle` trong frontend chạy API Testing InMemory + Next production qua ingress loopback, tạo các tài khoản tổng hợp, xác thực OTP/CSRF thật, lập/gửi/duyệt/tiếp nhận qua trình duyệt, kiểm quyền cũ/mới, PDF, inbox, số liệu, idempotency và responsive/axe. Ảnh/JSON ở `artifacts/member-lifecycle`; script dọn process/storage riêng. `QLCD_TEST_API_DLL` hỗ trợ DLL kiểm thử build ra thư mục riêng. UI quality bổ sung trang member-changes với dữ liệu theo trang; mock chỉ chứng minh hiển thị. Giữ test:browser và HTTP smoke cũ, cập nhật kỳ vọng route transfer nay gửi đề nghị thay vì chuyển tức thời.

`DecimalValidationCultureTests` giữ giới hạn tiền với ParseLimitsInInvariantCulture và kiểm vi-VN/de-DE/en-US; không nới min/max để vượt lỗi 400 do locale.

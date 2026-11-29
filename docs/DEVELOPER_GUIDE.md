# Hướng dẫn đọc và phát triển QLCD cho người mới

Khảo sát mã nguồn ngày **30/11/2026**. Tài liệu này giúp bạn tìm nơi sửa một chức năng và hiểu vì sao cần sửa ở đó. Đọc trước [quy tắc dự án](../AGENTS.md), sau đó dùng hướng dẫn này cùng [tổng quan](PROJECT_OVERVIEW.md). Quy tắc nghiệp vụ chi tiết vẫn nằm trong tài liệu chuyên đề được liên kết, không được thay bằng ví dụ ở đây.

**Mức độ bằng chứng:** “đã đối chiếu code” nghĩa là đã mở các file/symbol liên quan và lần theo lời gọi, không có nghĩa đã kiểm thử runtime. “Đã chạy trong lượt này” chỉ gồm phiên bản công cụ và kiểm liên kết/đường dẫn của tài liệu; không chạy ứng dụng, test, migration hay truy vấn database. Trong tài liệu, “đã đối chiếu” là kết luận từ source/manifest; “mẫu cú pháp” là hướng dẫn chưa thực thi; “cần xác nhận” là câu hỏi còn mở, không phải lỗi đã chứng minh. Kết quả kiểm thử trước đây nằm trong [TASK_TRACKER](TASK_TRACKER.md) và phải đọc kèm ngày, fixture và giới hạn. Không suy ra schema của một môi trường từ thư mục migration.

## 1. Đường đọc nhanh và bản đồ kho mã

Nếu được giao chức năng X: tìm trang X trong `src/app`, hàm gọi API trong `src/lib/api.ts`, route trong controller, command/query được gửi qua MediatR, rồi handler và DbSet mà handler sử dụng. Đọc test tương tự trước khi thiết kế thay đổi. Với xác thực và tệp, một phần nghiệp vụ nằm trực tiếp trong API; đừng chỉ tìm trong Application.

```text
QLCD/
├── frontend/qlcd-web/       Web Next.js, package.json, package-lock.json
│   ├── src/app/             Trang theo URL, layout, CSS chung
│   ├── src/components/      Form, bảng, dialog, điều hướng dùng chung
│   ├── src/lib/             API client, auth state, kiểu dữ liệu, useResource
│   ├── public/              Tài nguyên tĩnh; không đặt minh chứng ở đây
│   └── tests/               Browser smoke và UI fixture tổng hợp
├── backend/QLCD.sln         Solution gồm các project bên dưới
│   ├── QLCD.Api/            HTTP, phiên, CSRF, tệp, composition root
│   ├── QLCD.Application/    Command/query, validation, nghiệp vụ, interface
│   ├── QLCD.Domain/         Entity, enum, mã vai trò
│   ├── QLCD.Infrastructure/ EF Core, SQL Server, scope, audit, migration
│   ├── QLCD.Shared/         Thành phần chung như băm mật khẩu
│   └── QLCD.Tests/          xUnit: nghiệp vụ, quyền, SQL fixture
├── tools/                  HTTP/SQL smoke và luật kiểm tra mã
├── .github/workflows/       CI kiểm tra build, bảo mật, hồi quy
├── .agents/skills/          Quy trình làm việc theo loại nhiệm vụ
└── docs/                   Nghiệp vụ, thiết kế, vận hành và bằng chứng
```

| Khu vực | File nên mở đầu tiên; cách tìm tiếp |
| --- | --- |
| Web | [layout.tsx](../frontend/qlcd-web/src/app/layout.tsx) → [AppShell](../frontend/qlcd-web/src/components/AppShell.tsx) → [Sidebar.canOpenPage](../frontend/qlcd-web/src/components/Sidebar.tsx). Route `/members` tương ứng `src/app/members/page.tsx`; `[id]` là tham số động. |
| Client/state | [api.ts](../frontend/qlcd-web/src/lib/api.ts), [auth-context.tsx](../frontend/qlcd-web/src/lib/auth-context.tsx), [use-resource.ts](../frontend/qlcd-web/src/lib/use-resource.ts). Tìm tên hàm API được import trong trang. |
| API | [Program.cs](../backend/QLCD.Api/Program.cs) đăng ký dịch vụ và middleware; [ActivitiesController](../backend/QLCD.Api/Controllers/ActivitiesController.cs) là mẫu endpoint. |
| Application | [DependencyInjection](../backend/QLCD.Application/DependencyInjection.cs), [ValidationBehavior](../backend/QLCD.Application/Common/ValidationBehavior.cs), rồi `Features/<phân hệ>/Commands` hoặc `Queries`. Một file có thể chứa nhiều command/handler. |
| Domain | [BaseEntity](../backend/QLCD.Domain/Common/BaseEntity.cs), [DoanVien](../backend/QLCD.Domain/Entities/DoanVien.cs), [SecurityRoles](../backend/QLCD.Domain/Security/SecurityRoles.cs). Không nhầm enum chức vụ đoàn viên với vai trò tài khoản phần mềm. |
| Lưu trữ | [IQLCDDbContext](../backend/QLCD.Application/Common/Interfaces/IQLCDDbContext.cs) là hợp đồng; [QLCDDbContext](../backend/QLCD.Infrastructure/Data/QLCDDbContext.cs) là triển khai; [MemberChangeConfiguration](../backend/QLCD.Infrastructure/Data/MemberChangeConfiguration.cs) cấu hình workflow. Không có yêu cầu đi qua một generic repository: handler dùng DbSet/EF trực tiếp qua interface. |
| Kiểm thử/vận hành | [TESTING](TESTING.md), [SECURITY](SECURITY.md), [workflow CI](../.github/workflows/security.yml), [test-security-smoke.mjs](../tools/test-security-smoke.mjs), [test-sql.ps1](../tools/test-sql.ps1). |

Không chỉnh `node_modules`, `bin`, `obj`, `.next` hoặc artifact sinh ra để sửa chức năng. Không đưa cấu hình local, backup, token, QR/OTP hoặc hồ sơ thật vào Git. Một số project còn `Class1.cs`; đó không phải điểm vào nghiệp vụ.

## 2. Kiến trúc và công nghệ

Phiên bản dưới đây đã đối chiếu [package.json](../frontend/qlcd-web/package.json) và các project [Api](../backend/QLCD.Api/QLCD.Api.csproj), [Application](../backend/QLCD.Application/QLCD.Application.csproj), [Infrastructure](../backend/QLCD.Infrastructure/QLCD.Infrastructure.csproj), [Tests](../backend/QLCD.Tests/QLCD.Tests.csproj). Khi nâng cấp, đọc lockfile và hướng dẫn phiên bản đã cài, không dùng số ở đây làm cấu hình thay thế.

| Phần | Công nghệ và công việc |
| --- | --- |
| Giao diện | Next.js 16.4.6 App Router, React 19.3.1, TypeScript, Tailwind 4; Axios 1.21.1 gọi API, Lucide hiển thị icon. Manifest có React Hook Form/Zod; không có nghĩa mọi form dùng chúng. |
| HTTP | ASP.NET Core `net10.0`, Swagger/OpenAPI; Otp.NET 1.4.1 và QRCoder 1.9.0 hỗ trợ Authenticator. |
| Điều phối | MediatR 14.1.0 chuyển request đến handler; FluentValidation 12.1.1 và DataAnnotations kiểm dữ liệu. MediatR cần đối chiếu giấy phép ở môi trường đích. |
| Database | EF Core 10.0.15, SQL Server là provider triển khai; InMemory chỉ Development/Testing bật tường minh. InMemory không chứng minh khóa/transaction/ràng buộc SQL. |
| Kiểm thử | xUnit 2.5.3; Playwright Core 1.65.1, axe 4.13.0. CI dùng .NET 10 và Node 24; README yêu cầu Node ≥20.9. |

```mermaid
flowchart LR
  UI[Trang và component React] --> Client[api.ts / cookie / CSRF]
  Client --> HTTP[API v1: middleware + controller]
  HTTP --> Mediator[MediatR + validation]
  Mediator --> Handler[Handler / service Application]
  Handler --> Contract[IQLCDDbContext + interface scope]
  Contract --> EF[Infrastructure: EF / scope / audit]
  EF --> SQL[(SQL Server)]
  Handler --> Domain[Entity và enum Domain]
  HTTP --> Auth[Session / Authenticator API]
  HTTP --> Files[EvidenceFilesController + EvidenceStorage]
  Auth --> EF
  Files --> EF
  Files --> Disk[Kho PDF riêng]
```

Đây là hướng xử lý request, không phải sơ đồ tham chiếu project: Api tham chiếu Application/Infrastructure/Shared; Application tham chiếu Domain/Shared; Infrastructure tham chiếu Application/Domain/Shared. Domain giữ mô hình dữ liệu, Application quyết định nghiệp vụ, Infrastructure hiện thực việc lưu trữ. Có các ngoại lệ đã có chủ đích trong code như Authenticator/tệp xử lý tại API; khi mở rộng cần theo pattern gần nhất, không tự di chuyển cả kiến trúc.

### Hợp đồng web và API

- [api.ts](../frontend/qlcd-web/src/lib/api.ts) tạo Axios client tại `/api/v1`, lấy CSRF token và thêm `X-CSRF-Token` cho request ghi; interceptor xử lý phiên hết hạn. Không tự tạo client bỏ các bước này.
- [next.config.ts](../frontend/qlcd-web/next.config.ts) chỉ rewrite API tới `127.0.0.1:5023` trong development. Production cần ingress cùng origin phân luồng web/API; `next start` riêng không thay ingress. [proxy.ts](../frontend/qlcd-web/src/proxy.ts) đặt CSP/nonce và no-store, không phải proxy nghiệp vụ đến backend.
- DTO là dữ liệu được gửi qua mạng, thường là record command hoặc projection trong query. Không có một thư mục DTO duy nhất. Enum JSON dùng chuỗi, từ chối số theo Program.cs. PUT thông thường yêu cầu ID route trùng ID body; các hàm update trong api.ts gắn ID đúng.
- Đừng giả định mọi danh sách cùng envelope: phần lớn dùng `data` + `hasMore`; Members có `data.items/totalCount/page/pageSize`; MemberChanges bọc kết quả riêng; Finance có tổng theo bộ lọc. Đọc controller, query và kiểu TS cùng nhau.
- [ApiErrors](../backend/QLCD.Api/Security/ApiErrors.cs) chuyển lỗi sang ProblemDetails có `message`, `status`, `traceId`: validation 400, quyền 403, không tìm thấy 404, xung đột 409, dữ liệu gián đoạn 503. Rate limit có thể trả 429. Không suy ra mọi exception đều trả nguyên văn message của handler.

### Quyền chức năng khác phạm vi tổ chức

[SecurityRoles](../backend/QLCD.Domain/Security/SecurityRoles.cs) định nghĩa ADMIN, CDCS, CDBP, TOCD. ADMIN quản lý kỹ thuật, **không mặc nhiên được ghi nghiệp vụ Business** (CDCS/CDBP/TOCD). [CurrentUserService](../backend/QLCD.Infrastructure/Services/CurrentUserService.cs) lấy actor/role/OrganizationId từ principal đã xác thực; không tin actor hay đơn vị do body tự khai.

[OrganizationScopeService](../backend/QLCD.Infrastructure/Services/OrganizationScopeService.cs) lọc đơn vị mà người dùng được quản lý: ADMIN/CDCS có phạm vi rộng; CDBP là gốc và con phù hợp, TOCD là tổ của tài khoản, cùng kiểm đơn vị hoạt động. [OrganizationAccess.OperationalUnits](../backend/QLCD.Application/Common/OrganizationLifecycle.cs) kiểm cả tổ tiên. Quyền đọc danh sách phải lọc **trước** tổng hợp/phân trang; ghi phải kiểm đối tượng cũ và đích mới nếu thay đơn vị. Sidebar chỉ hỗ trợ trải nghiệm, không bảo vệ API.

Phiên là cookie HttpOnly, token phiên được băm trong SQL. [SessionAuthenticationHandler](../backend/QLCD.Api/Security/SessionAuthenticationHandler.cs) kiểm hạn, SecurityVersion, tài khoản và đơn vị; phiên chưa hoàn tất MFA/đổi mật khẩu không được cấp role claim để vào API nghiệp vụ. CSRF và OTP giải quyết hai việc khác nhau: chống request giả mạo và chứng minh yếu tố xác thực thứ hai.

## 3. Bản đồ nghiệp vụ đang có trong code

Các thao tác trong bảng đã tìm thấy route/controller/handler tương ứng; chưa chạy thử trong lượt khảo sát này. Các API trong bảng có tiền tố `/api/v1`. Quyền là tóm tắt cho người tìm code; controller **và** handler mới là nguồn kiểm cụ thể. Không dùng bảng để cấp quyền mới.

| Phân hệ / trang | Ai, thao tác và dữ liệu chính | Điểm vào backend và nơi tìm tiếp |
| --- | --- | --- |
| [Đăng nhập](../frontend/qlcd-web/src/app/login/page.tsx), [bảo mật tài khoản](../frontend/qlcd-web/src/app/account-security/page.tsx) | Tài khoản hợp lệ: mật khẩu → OTP; thiết lập lần đầu thêm mã kích hoạt, QR; đổi mật khẩu, mã khôi phục. | [AuthController](../backend/QLCD.Api/Controllers/AuthController.cs), [AuthenticatorController](../backend/QLCD.Api/Controllers/AuthenticatorController.cs), [LoginCommand](../backend/QLCD.Application/Features/Auth/Commands/Login/LoginCommand.cs); TaiKhoan/AuthSession/LoginAttempt. |
| [Tổng quan](../frontend/qlcd-web/src/app/page.tsx), [cây tổ chức](../frontend/qlcd-web/src/app/organizations/page.tsx) | Staff đọc theo scope; ADMIN/CDCS tạo/sửa/ngừng/khôi phục. DonViCongDoan, MaParent/MaKhoi; tạo đơn vị có tài khoản liên quan. | [UnionUnitsController](../backend/QLCD.Api/Controllers/UnionUnitsController.cs), [CreateUnionUnitCommand](../backend/QLCD.Application/Features/UnionUnits/Commands/CreateUnionUnit/CreateUnionUnitCommand.cs), [OrganizationLifecycle](../backend/QLCD.Application/Common/OrganizationLifecycle.cs), [GetUnionStatsQuery](../backend/QLCD.Application/Features/UnionUnits/Queries/GetUnionStats/GetUnionStatsQuery.cs). |
| [Tài khoản](../frontend/qlcd-web/src/app/accounts/page.tsx) | ADMIN xem/khóa/mở khóa/cấp mã; hai reset còn cần ID quản trị được cấu hình. Không tự reset/mở khóa qua API quản trị; không áp dụng cho tài khoản ADMIN đích. | [AccountsController](../backend/QLCD.Api/Controllers/AccountsController.cs), [AccountCommands](../backend/QLCD.Application/Features/Accounts/Commands/AccountCommands.cs), [CredentialResetPermission](../backend/QLCD.Application/Features/Accounts/Commands/CredentialResetPermission.cs). |
| [Danh mục](../frontend/qlcd-web/src/app/catalogs/page.tsx), [khối quản lý](../frontend/qlcd-web/src/components/ManagementBlocksPanel.tsx) | UI ADMIN/CDCS; staff có lookup API. ADMIN ghi. DanhMucDungChung và KhoiChuyenMon là hai nguồn khác nhau, không seed khối trùng. Không có DELETE khối. | [CatalogsController](../backend/QLCD.Api/Controllers/CatalogsController.cs), [ManagementBlocksController](../backend/QLCD.Api/Controllers/ManagementBlocksController.cs), [ManagementBlocks](../backend/QLCD.Application/Features/ManagementBlocks/ManagementBlocks.cs). |
| [Đoàn viên](../frontend/qlcd-web/src/app/members/page.tsx), [chi tiết](../frontend/qlcd-web/src/app/members/[id]/page.tsx) | Staff quản lý theo scope; xóa giới hạn ADMIN/CDCS. Hồ sơ, ngoại ngữ, biến động; tiếp nhận tại tổ hoạt động hoặc CDBP hoạt động chưa có tổ. Không đổi trạng thái qua sửa metadata. | [UnionMembersController](../backend/QLCD.Api/Controllers/UnionMembersController.cs), [CreateUnionMemberCommand](../backend/QLCD.Application/Features/UnionMembers/Commands/CreateUnionMember/CreateUnionMemberCommand.cs), [UpdateUnionMemberCommand](../backend/QLCD.Application/Features/UnionMembers/Commands/UpdateUnionMember/UpdateUnionMemberCommand.cs), [MemberAdmission](../backend/QLCD.Application/Common/MemberAdmission.cs). |
| [Biến động](../frontend/qlcd-web/src/app/member-changes/page.tsx) | Staff theo action/scope: lập/gửi, CDCS duyệt; đúng bên đích tiếp nhận. ADMIN không mặc nhiên duyệt/tiếp nhận. Chuyển/ngừng/khôi phục/chuyển ra ngoài, lịch sử, inbox, quân số. | [MemberChangesController](../backend/QLCD.Api/Controllers/MemberChangesController.cs), [MemberChangeService](../backend/QLCD.Application/Features/MemberChanges/MemberChangeService.cs), [MemberChangeQueries](../backend/QLCD.Application/Features/MemberChanges/MemberChangeQueries.cs); quy tắc tại [MEMBER_LIFECYCLE](business/MEMBER_LIFECYCLE.md). |
| [Hoạt động](../frontend/qlcd-web/src/app/activities/page.tsx) | Staff đọc; Business tạo/sửa, CDCS/CDBP xóa; HoatDongCongDoan và minh chứng. | [ActivitiesController](../backend/QLCD.Api/Controllers/ActivitiesController.cs), [ActivityCommands](../backend/QLCD.Application/Features/Activities/Commands/ActivityCommands.cs), [GetActivitiesQuery](../backend/QLCD.Application/Features/Activities/Queries/GetActivities/GetActivitiesQuery.cs). |
| [Tài chính](../frontend/qlcd-web/src/app/finance/page.tsx) | CDCS/CDBP nghiệp vụ; TOCD chỉ thu đoàn phí `THU_DOAN_PHI`; ADMIN không truy cập nghiệp vụ này. Tổng thu/chi tính trong query trước phân trang. | [FinanceController](../backend/QLCD.Api/Controllers/FinanceController.cs), [FinanceCommands](../backend/QLCD.Application/Features/Finance/Commands/FinanceCommands.cs), [GetFinanceQuery](../backend/QLCD.Application/Features/Finance/Queries/GetFinance/GetFinanceQuery.cs); TaiChinhCongDoan. |
| [Phúc lợi](../frontend/qlcd-web/src/app/welfare/page.tsx) | Business theo scope, CDCS/CDBP xóa; hỗ trợ đoàn viên, kinh phí, PDF. | [WelfareController](../backend/QLCD.Api/Controllers/WelfareController.cs), [WelfareCommands](../backend/QLCD.Application/Features/Welfare/Commands/WelfareCommands.cs); PhucLoiDoanVien. |
| [Sáng kiến](../frontend/qlcd-web/src/app/initiatives/page.tsx) | Business theo scope, CDCS/CDBP xóa; đề tài, thành viên liên quan, minh chứng. | [InitiativesController](../backend/QLCD.Api/Controllers/InitiativesController.cs), [InitiativeCommands](../backend/QLCD.Application/Features/Initiatives/Commands/InitiativeCommands.cs); SangKien. |
| [Thi đua](../frontend/qlcd-web/src/app/emulations/page.tsx), [tổng hợp](../frontend/qlcd-web/src/app/quality/page.tsx) | Business theo scope; quyền duyệt cuối trong handler, CDCS/CDBP xóa. Tổng hợp theo năm từ hồ sơ thực, không mặc định là thang xếp loại chính thức đã nghiệm thu. | [EmulationsController](../backend/QLCD.Api/Controllers/EmulationsController.cs), [EmulationCommands](../backend/QLCD.Application/Features/Emulations/Commands/EmulationCommands.cs), [GetEmulationSummaryQuery](../backend/QLCD.Application/Features/Emulations/Queries/GetEmulations/GetEmulationSummaryQuery.cs); ThiDuaCongDoan. |
| [Minh chứng](../frontend/qlcd-web/src/components/EvidenceUpload.tsx) | Theo module, scope, người tải, liên kết và trạng thái; không có quyền tải PDF tự động chỉ vì thấy lịch sử cá nhân. | [EvidenceFilesController](../backend/QLCD.Api/Controllers/EvidenceFilesController.cs), [EvidenceLinks](../backend/QLCD.Application/Common/EvidenceLinks.cs), [EvidenceStorage](../backend/QLCD.Api/Security/EvidenceStorage.cs); metadata SQL + tệp ngoài webroot. |

Đơn vị ngừng giữ ID/FK, không cascade trạng thái con; có con kể cả con ngừng thì không được ngừng đơn vị cha. Khôi phục đơn vị độc lập không mở khóa tài khoản. Mở khóa có xác thực admin được phối hợp khôi phục đúng đơn vị liên kết; không mở khóa tài khoản khác. Khối quản lý là thuộc tính phân loại của đơn vị, không phải node hay biên phân quyền.

## 4. Bốn luồng đầu-cuối để mở code theo

### 4.1. Đăng nhập, OTP và thiết lập Authenticator

1. [LoginPage](../frontend/qlcd-web/src/app/login/page.tsx) gọi `useAuth().login`; [AuthProvider](../frontend/qlcd-web/src/lib/auth-context.tsx) gọi `loginApi` trong [api.ts](../frontend/qlcd-web/src/lib/api.ts). POST `/auth/login` gửi username/password; chỉ thêm activationCode khi người dùng chọn thiết lập. Frontend hiển thị lỗi và trạng thái busy, không tự lưu bearer token vào localStorage.
2. [AuthController.SignIn](../backend/QLCD.Api/Controllers/AuthController.cs) gửi `LoginCommand` qua MediatR. `ValidationBehavior` và DTO kiểm đầu vào. [LoginCommandHandler.Handle](../backend/QLCD.Application/Features/Auth/Commands/Login/LoginCommand.cs) kiểm mật khẩu băm, tài khoản/đơn vị/tổ tiên, hạn mật khẩu tạm và MFA. [LoginAttemptGuard.RunAsync](../backend/QLCD.Application/Features/Auth/Commands/Login/LoginAttemptGuard.cs) dùng transaction và khóa SQL theo tài khoản; lỗi mật khẩu/kích hoạt/OTP dùng chung LoginAttempts, 5 lần khóa 10 phút UTC.
3. Đã có MFA: API trả HTTP 202 với challenge có hạn, **chưa cấp phiên nghiệp vụ**. `verifyLoginAuthenticator` POST `/auth/login/authenticator` gửi challenge/code; handler kiểm phiên bản bảo mật, OTP và chống dùng lại bước thời gian qua [TotpVerifier](../backend/QLCD.Api/Security/TotpVerifier.cs). Thành công tạo AuthSession/token hash, audit, cập nhật LastMfaStep và xóa bộ đếm trong SaveChanges của guard; cookie HttpOnly do controller trả về.
4. Chưa có MFA: mật khẩu + activationCode hợp lệ tạo phiên giới hạn. [AccountSecurityPage](../frontend/qlcd-web/src/app/account-security/page.tsx) dùng `beginAuthenticatorSetup` và `confirmAuthenticatorSetup`; [AuthenticatorController.Setup/Confirm](../backend/QLCD.Api/Controllers/AuthenticatorController.cs) giữ khóa thiết lập được bảo vệ trong AuthSession, xác nhận OTP, cập nhật TaiKhoan, thu hồi phiên cũ và cấp phiên mới, hiển thị mã khôi phục một lần. Đây là logic ở API, không có handler MediatR riêng cho mọi bước.
5. Request tiếp theo qua SessionAuthenticationHandler kiểm token/hạn/SecurityVersion và cấp claims phù hợp. Phiên chưa hoàn tất không có role để truy cập nghiệp vụ. [AppShell.AuthGuard](../frontend/qlcd-web/src/components/AppShell.tsx) đưa người dùng về bước cần thiết, nhưng backend vẫn phải chặn độc lập. Sai factor trả 401 hoặc 429 khi khóa; DB gián đoạn có thể trả 503. Xem [AUTHENTICATION](AUTHENTICATION.md) và [ACCOUNT_RECOVERY](ACCOUNT_RECOVERY.md) cho chi tiết đổi mật khẩu/reset/khôi phục.

### 4.2. Tạo hoạt động có minh chứng

1. [ActivitiesPage.handleSubmit](../frontend/qlcd-web/src/app/activities/page.tsx) kiểm trường bắt buộc, khóa gửi lặp, gọi `createActivityApi(ActivityInput)` → POST `/activities`. Khi sửa, `updateActivityApi` gửi PUT có ID body/route nhất quán. Thành công đóng dialog và tải lại danh sách; lỗi giữ phản hồi trong UI, finally bỏ trạng thái submitting.
2. [ActivitiesController.Create](../backend/QLCD.Api/Controllers/ActivitiesController.cs) yêu cầu `SecurityRoles.Business`; middleware yêu cầu phiên đầy đủ và CSRF. Body là [CreateActivityCommand](../backend/QLCD.Application/Features/Activities/Commands/ActivityCommands.cs): DonViId, tên/loại/thời gian/địa điểm/kinh phí, FileMinhChungUrl… ValidationBehavior chạy DataAnnotations; decimal dùng giới hạn parse invariant.
3. `CreateActivityCommandHandler.Handle` kiểm `IsInScopeAsync(DonViId)`, tạo [HoatDongCongDoan](../backend/QLCD.Domain/Entities/HoatDongCongDoan.cs), thêm vào `HoatDongCongDoans`. `EvidenceLinks.AttachAsync` kiểm GUID tệp, module/đơn vị, uploader, hạn pending và quan hệ hiện có. Tên `FileMinhChungUrl` không có nghĩa được chấp nhận URL tùy ý; phải dùng giá trị API client/kiểu dữ liệu hiện hành.
4. Hoạt động và metadata liên kết tệp được lưu bằng cùng `SaveChangesAsync`; [AuditLogInterceptor](../backend/QLCD.Infrastructure/Interceptors/AuditLogInterceptor.cs) thêm audit. Với SQL, SaveChanges dùng transaction EF cho tập thay đổi đó; không nhầm với transaction nhiều lần SaveChanges như luồng mở khóa.
5. Tải tệp trước đó là request riêng: EvidenceUpload → upload API → EvidenceStorage kiểm PDF/quét theo cấu hình, metadata EvidenceFiles, quota/transaction SQL. Tệp chưa liên kết có hạn. Nếu tạo hoạt động thất bại, lần upload trước không tự biến mất vì rollback của hoạt động. Download kiểm quyền lại và ghi audit; SQL và filesystem không phải một transaction phân tán. Cần giữ cơ chế dọn pending và phục hồi đồng bộ theo [SECURITY](SECURITY.md).

### 4.3. ADMIN mở khóa và khôi phục đúng đơn vị liên kết

1. [AccountsPage](../frontend/qlcd-web/src/app/accounts/page.tsx) mở FormDialog, yêu cầu checkbox, mật khẩu hiện tại và OTP mới của admin. `unlockAccountApi(id, confirmed, currentPassword, code)` POST `/accounts/{id}/unlock`; X/Escape/Hủy chưa gửi chỉ đóng dialog, khi submitting khóa đóng.
2. [AccountsController.Unlock](../backend/QLCD.Api/Controllers/AccountsController.cs) yêu cầu ADMIN, kiểm Confirmed, rate limit; lấy SessionVersion/actor từ phiên, gửi `UnlockAccount`. DTO `UnlockAccountRequest` giới hạn mật khẩu và OTP 6 số.
3. [AccountCommands.Handle(UnlockAccount)](../backend/QLCD.Application/Features/Accounts/Commands/AccountCommands.cs) mở transaction Serializable trên SQL. `LoadAsync` chặn self và ADMIN đích, đọc tài khoản cũ kể cả legacy ẩn. Handler xác minh actor, mật khẩu, MFA, SecurityVersion; không chỉ dựa vào checkbox của UI.
4. Nếu đơn vị liên kết chưa hoạt động, gọi [OrganizationLifecycle.ChangeAsync](../backend/QLCD.Application/Common/OrganizationLifecycle.cs) trong **cùng transaction**. Cha phải hoạt động trước. Giữ ID/FK/MaKhoi, không cascade mở khóa; thu hồi phiên bị ảnh hưởng bằng SecurityVersion. Sau đó mở đúng target, lưu OTP đã dùng và audit `AUTH_ACCOUNT_UNLOCK`, SaveChanges rồi commit.
5. Lỗi ở bất cứ bước nào trước commit khiến transaction dispose/rollback toàn bộ, kể cả SaveChanges bên trong lifecycle. API trả lỗi tương ứng, UI giữ dialog để xem lỗi. Kết quả `UnlockAccountResult` báo AccountActive/OrganizationRestored/OrganizationId. Đây khác quyền reset: hai reset cần thêm [CredentialResetPermission](../backend/QLCD.Application/Features/Accounts/Commands/CredentialResetPermission.cs) theo ID cấu hình, không áp quyền đó để suy ra mọi ADMIN được reset.

### 4.4. Chuyển sinh hoạt qua phê duyệt và tiếp nhận

```mermaid
stateDiagram-v2
  [*] --> Draft
  Draft --> PendingApproval: Submit
  PendingApproval --> Returned: Return
  Returned --> PendingApproval: Submit
  PendingApproval --> Rejected: Reject
  PendingApproval --> PendingReception: Approve chuyển nội bộ
  PendingReception --> Completed: Receive
  PendingReception --> ReceptionRejected: RejectReception
  PendingApproval --> Completed: Approve loại không cần tiếp nhận
```

Sơ đồ rút gọn; quyền Cancel, ngày dự kiến và mọi điều kiện xem [MEMBER_LIFECYCLE](business/MEMBER_LIFECYCLE.md). Không coi sơ đồ là danh sách action có thể gọi tùy ý.

1. [MemberChangeForm](../frontend/qlcd-web/src/components/MemberChangeForm.tsx) lưu nháp; [MemberChangesPage](../frontend/qlcd-web/src/app/member-changes/page.tsx) đọc detail/actions, gọi `actMemberChange(id, operation, version, comment)` trong api.ts. Gửi/duyệt/nhận là POST `/member-changes/{id}/{verb}` với `MemberChangeActionBody` (Version, Comment). UI lấy action từ backend, có busy/error, refresh sau thành công.
2. [MemberChangesController](../backend/QLCD.Api/Controllers/MemberChangesController.cs) cho Staff vào, gán Action/Id/Trace từ route và gửi `MemberChangeCommand`; không để client tự nhận một nguồn hoặc người duyệt. `MemberChangeCommandHandler` gọi [MemberChangeService.ExecuteAsync](../backend/QLCD.Application/Features/MemberChanges/MemberChangeService.cs).
3. Service kiểm actor, nguồn/đích/trạng thái/Version, duyệt chỉ CDCS, tiếp nhận bởi đúng bên đích hoặc CDBP quản lý đích. SQL dùng transaction Serializable và `sp_getapplock` theo member ID; InMemory có semaphore riêng để fixture tuần tự. Một đề nghị mở/một giai đoạn mở được bảo vệ thêm bằng index trong MemberChangeConfiguration.
4. Draft/PendingApproval/PendingReception không đổi vị trí/quân số. Khi đủ điều kiện, `Complete` cập nhật **cùng** DoanVien, đóng/mở MembershipPeriods, ghi MemberOfficeHistorys và LichSuBienDongs, kết thúc chức vụ cũ phù hợp; không chuyển đơn vị/quyền TaiKhoan, không sửa DonViId chứng từ cũ. MemberChangeRequest/Event/Notification/audit được lưu và commit cùng transaction.
5. Lỗi/Version cũ trả 409 theo ApiErrors, không hoàn tất một phần. Nhận lặp bởi bên đích hợp lệ được xử lý idempotent (không tạo thêm lịch sử). [MemberChangeQueries](../backend/QLCD.Application/Features/MemberChanges/MemberChangeQueries.cs) lọc quyền trước tổng/phân trang; báo cáo `asOf` không tự suy lịch sử thiếu. [MemberChangeReminderWorker](../backend/QLCD.Api/Services/MemberChangeReminderWorker.cs) nhắc quá hạn nội bộ; không tự duyệt, không gửi email.
6. Client cũ gọi [TransferUnionMemberCommandHandler](../backend/QLCD.Application/Features/UnionMembers/Commands/TransferUnionMember/TransferUnionMemberCommand.cs) qua `/union-members/{id}/transfer` vẫn được route/envelope v1 nhưng nay tạo/gửi đề nghị. HTTP 200 **không** chứng minh đã đổi đơn vị; theo dõi workflowState/statusUrl.

## 5. Bắt đầu một chức năng mới

### Checklist triển khai

1. **Chốt hành vi trước:** ai làm, làm trên đối tượng nào, scope nào, trạng thái đầu/cuối, dữ liệu vào/ra, tác động hồ sơ/chứng từ/quân số, lỗi và hành vi khi gửi lặp. Nếu chưa rõ quyền hay phê duyệt, hỏi chủ nghiệp vụ trước khi mở quyền.
2. **Đọc Git/hướng dẫn:** `git status --short`, `git diff`, root AGENTS và AGENTS con. Tách thay đổi của mình khỏi thay đổi có sẵn. Đừng reset/clean để tạo cây sạch.
3. **Tìm mẫu thật:** dùng `rg --files frontend/qlcd-web/src/app backend/QLCD.Application/Features` và `rg -n 'CreateActivity|activities' frontend/qlcd-web/src backend/QLCD.Api/Controllers backend/QLCD.Application`. Thay từ tìm bằng phân hệ gần yêu cầu, không sao chép nguyên quyền của module khác.
4. **Lập bảng ảnh hưởng:** trang/component → hàm api.ts/kiểu TS → route/DTO → validator/handler → entity/DbContext → migration → quyền/scope → test → tài liệu. Chỉ thêm cột/thành phần thực sự cần.
5. **Chốt hợp đồng trước, triển khai từ trong ra:** quy tắc và trạng thái, model nếu cần, DTO/validation/handler/query, endpoint, API client, UI. Mọi request có cancellation token; không nhận actor từ body; PUT kiểm ID. Đọc Next docs đã cài trước khi thay layout/router/proxy.
6. **Schema:** thêm entity/DbSet vào Domain, IQLCDDbContext và QLCDDbContext khi có dữ liệu mới. Cấu hình nullable/max length/FK/index/concurrency/filter rõ ràng, không chỉ thêm thuộc tính C#. Nếu không đổi model EF thì thường không cần migration; nếu đổi metadata token vẫn phải đối chiếu snapshot bằng lệnh bên dưới.
7. **Migration:** sinh bằng EF, review cả Up/Down/snapshot/SQL và tác động dữ liệu cũ. Dùng fixture SQL riêng kiểm schema trống, nâng schema có dữ liệu tổng hợp và chạy lặp. Không chạy `--migrate`, `database update`, seed hoặc SQL sửa dữ liệu trên môi trường thật khi chưa được phê duyệt và có phương án backup/phục hồi.
8. **UI:** tái sử dụng [DataTable](../frontend/qlcd-web/src/components/DataTable.tsx), [ListPager](../frontend/qlcd-web/src/components/ListPager.tsx), [TableText](../frontend/qlcd-web/src/components/TableText.tsx), [FormDialog](../frontend/qlcd-web/src/components/FormDialog.tsx), [DialogCloseButton](../frontend/qlcd-web/src/components/DialogCloseButton.tsx), [MemberSelect](../frontend/qlcd-web/src/components/MemberSelect.tsx), LoadState/Notice/useResource. Theo [DESIGN_SYSTEM](DESIGN_SYSTEM.md); pager ngoài cuộn, dialog tới được nút cuối, label/focus và trạng thái tải/rỗng/lỗi rõ ràng.
9. **Test theo rủi ro:** đường đúng và bị từ chối, role khác, ngoài scope, input biên, ID sai, truy cập trực tiếp API; thay đổi nhiều bước cần race/rollback/idempotency trên SQL. Giao diện cần lỗi mạng, dữ liệu dài/lớn, pagination, responsive, bàn phím và hồi quy component dùng chung. Không dùng mock UI để khẳng định quyền backend đúng.
10. **Bàn giao:** chạy ma trận bên dưới phù hợp phạm vi; ghi lệnh, kết quả, số skip và giới hạn; cập nhật tài liệu nghiệp vụ/vận hành và TASK_TRACKER. Review `git diff --stat`, `git diff --check`, `git diff -- <file>` và `git status --short`; kiểm cả file mới chưa tracked. Không đưa artifact chứa dữ liệu thật hoặc secret vào commit.

### Ví dụ học CRUD: thêm một nhóm danh mục đơn giản

CRUD là tạo–đọc–sửa–xóa. Ví dụ này là kế hoạch tra cứu, **không triển khai chức năng mới**: giả sử nghiệp vụ đã duyệt một nhóm danh mục mã/tên dùng chung, không có phạm vi đơn vị hoặc phê duyệt.

- Mở [catalogs/page.tsx](../frontend/qlcd-web/src/app/catalogs/page.tsx), xác định cách chọn nhóm, bảng và dialog hiện có. Đọc `getCatalogsPage/createCatalogApi/updateCatalogApi/deleteCatalogApi` ở api.ts; giữ contract và ID body cho update.
- Lần tới [CatalogsController](../backend/QLCD.Api/Controllers/CatalogsController.cs): lookup đọc và quyền ADMIN ghi. Mở [CreateCatalogCommandHandler](../backend/QLCD.Application/Features/Catalogs/Commands/CreateCatalog/CreateCatalogCommand.cs), [UpdateCatalogCommand](../backend/QLCD.Application/Features/Catalogs/Commands/UpdateCatalog/UpdateCatalogCommand.cs), [DeleteCatalogCommand](../backend/QLCD.Application/Features/Catalogs/Commands/DeleteCatalog/DeleteCatalogCommand.cs), [GetCatalogsQuery](../backend/QLCD.Application/Features/Catalogs/Queries/GetCatalogs/GetCatalogsQuery.cs).
- Entity [DanhMucDungChung](../backend/QLCD.Domain/Entities/DanhMucDungChung.cs) có Loai/Ma/Ten/ThuTu/TrangThai/GhiChu; model có unique index `(Loai, Ma)`. Create chuẩn hóa mã và kiểm trùng trước Add/SaveChanges, DB vẫn là hàng rào cho race. Nếu chỉ thêm nhóm dùng schema cũ, đừng tạo bảng/migration không cần thiết; việc seed phải có phạm vi được duyệt. Không dùng ví dụ này cho `KhoiChuyenMon`, vì code từ chối nguồn khối trùng.
- Test: ADMIN đúng dữ liệu, non-ADMIN ghi bị chặn, thiếu trường/quá dài theo contract, mã trùng, update ID lệch, paging/tìm kiếm, lỗi SaveChanges và xác nhận xóa/Hủy. Tìm pattern assertion trong [QLCDTests](../backend/QLCD.Tests/QLCDTests.cs), [SecurityTests](../backend/QLCD.Tests/SecurityTests.cs) và [ui-quality.mjs](../frontend/qlcd-web/tests/ui-quality.mjs); bổ sung ca theo quy tắc mới, không khẳng định ca nhóm mới đã tồn tại.
- Nếu chức năng mới thực chất là hồ sơ theo đơn vị, dùng ActivityCommands làm mẫu kiểm scope và EvidenceLinks, không dùng Catalogs để bỏ qua kiểm quyền đối tượng. Nếu có duyệt, dùng workflow có trạng thái thay vì nút PUT đổi trạng thái trực tiếp.

## 6. Chạy local và kiểm thử an toàn

### Yêu cầu và cấu hình

Đã chạy trong lượt khảo sát: `dotnet --version` → **10.0.301**, `node --version` → **v22.23.1**, `npm --version` → **11.18.0**. Đây là máy khảo sát, không phải yêu cầu phiên bản cố định. Các lệnh bên dưới đã đối chiếu manifest/README/CI nhưng **không chạy lại trong lượt tài liệu này**.

Lệnh chỉ đọc phiên bản đã chạy trên máy khảo sát: `dotnet --version` → `10.0.301`, `node --version` → `v22.23.1`, `npm --version` → `11.18.0`; đây là môi trường quan sát, không thay yêu cầu CI.

Đọc [README](../README.md) để khởi tạo local; có ví dụ PowerShell dùng InMemory, bootstrap tài khoản thử và activation code nhập riêng. Dùng môi trường Development/Testing, dữ liệu tổng hợp, kho tệp riêng. InMemory mất khi dừng API; không dùng thay database triển khai. Không tái sử dụng tài khoản hoặc mã thật cho fixture.

Program.cs đọc `appsettings.Local.json` tùy chọn, rồi biến môi trường/tham số dòng lệnh có ưu tiên cao hơn. File local bị Git bỏ qua: tự chuẩn bị theo môi trường được phép, không sao chép giá trị vào tài liệu. SQL cần chuỗi `DefaultConnection` cho runtime và `Migration` cho nâng schema. Đừng cho rằng chỉ đặt `ASPNETCORE_ENVIRONMENT=Development` là chuyển sang InMemory: phải bật `Data__UseInMemory=true` tường minh. Việc bootstrap/seed cũng là ghi dữ liệu.

| Mục đích / thư mục chạy | Lệnh đã tìm thấy | Điều kiện và ảnh hưởng |
| --- | --- | --- |
| Restore backend / gốc | `dotnet restore backend/QLCD.sln --locked-mode` | Tải dependency theo lockfile; không migrate. |
| Web dependency / frontend | `npm ci --no-audit --no-fund` | Cài theo package-lock, thay node_modules. |
| API / gốc | `dotnet run --project backend/QLCD.Api --no-launch-profile -- --urls http://127.0.0.1:5023` | Chỉ chạy sau khi chủ động chọn cấu hình local; xem README cho biến môi trường/fixture. Worker có thể ghi nhắc việc, không coi khởi động là read-only. |
| Web / frontend | `npm run dev -- --hostname 127.0.0.1` | Mở `http://127.0.0.1:3000/login`; rewrite API đến 5023. |
| Backend build/test / gốc | `dotnet build backend/QLCD.sln --no-restore`; `dotnet test backend/QLCD.sln --no-build --no-restore` | Restore trước. SQL test có thể skip khi chưa cấu hình; xem TESTING. Chỉ cung cấp biến kết nối fixture riêng. |
| HTTP smoke / gốc | `node tools/test-security-smoke.mjs` | Build API Debug trước; script khởi động fixture Testing riêng. Có tạo dữ liệu tổng hợp. |
| Web checks / frontend | `npm run lint -- --max-warnings 0`; `npm run build`; `npm run typecheck` | Build sinh kiểu Next nên thuận tiện chạy typecheck sau build trên checkout mới. Không coi build thành công là API/SQL hoạt động. |
| Browser / frontend | `npm run test:browser`; `npm run test:ui`; `npm run test:member-lifecycle` | Build API Debug/web trước theo fixture; Chrome/Chromium, `QLCD_CHROMIUM_PATH` nếu cần. Dùng loopback, dữ liệu riêng; UI mock không kiểm SQL. |
| Hydration / frontend | `npm run test:hydration` | Kiểm tra mới có trong working tree của lượt trước, chưa commit tại thời điểm khảo sát; xem TESTING cho development control và Chrome path. Không nằm trong bước CI hiện hành. |
| EF model / gốc | `dotnet ef migrations has-pending-model-changes --project backend/QLCD.Infrastructure --startup-project backend/QLCD.Api --no-build` | Cần EF CLI và build trước. Design-time factory cấu hình SQL provider không gắn chuỗi kết nối thật; kiểm model, không apply database. |
| Tạo migration / gốc | `dotnet ef migrations add TenMigration --project backend/QLCD.Infrastructure --startup-project backend/QLCD.Api` | Mẫu cú pháp theo project/factory và EF CLI, chưa chạy trong khảo sát; ghi file source, phải review. Không chạy chỉ để thử đọc code. |
| Diễn tập SQL / gốc, Windows | `./tools/test-sql.ps1 -RehearseRestore` | PowerShell, SQL Express, Windows Authentication, sqlcmd/EF CLI và quyền tạo/drop DB fixture. Không phải lệnh dùng nguyên trạng cho Docker macOS. |

Xem [TESTING](TESTING.md) cho biến fixture `QLCD_TEST_SQL_CONNECTION`, `QLCD_TEST_LOGIN_SQL_CONNECTION`, `QLCD_TEST_UNLOCK_SQL_CONNECTION`, `QLCD_TEST_LIFECYCLE_SQL_CONNECTION`. Một số fixture tạo/drop database; không trỏ vào QLCD_Local hay database dùng chung. Browser/HTTP có `QLCD_TEST_API_DLL` khi API build riêng. Artifact sinh ra không phải dữ liệu sản phẩm.

**Lệnh có tác động dữ liệu:** cờ API `--migrate`, `--initialize-data`, `--bootstrap-admin`, `--provision-account`, `--issue-mfa-enrollment`, `--expire-sessions`, `--expire-pending-evidence`; mỗi lần chỉ một thao tác. Không chạy chúng theo tài liệu này trên môi trường dùng chung. Cần xác nhận phạm vi, backup SQL/tệp/key ring và diễn tập phục hồi theo [SECURITY](SECURITY.md). Sau thay đổi hồ sơ tùy chọn mã nhân viên, schema có mười migration trong source, mới nhất `20261129234336_OptionalMemberEmployeeNumber`; đó không phải xác nhận mười migration đã áp ở mọi nơi. `GuardScopedWrites` có Up/Down trống vì đồng bộ metadata, không phải migration được phép bỏ.

CI còn quét secret bằng Gitleaks, luật Semgrep, advisory dependency và SBOM; xem [workflow](../.github/workflows/security.yml) để biết phiên bản/lệnh hiện hành. Trước phát hành đối chiếu [cổng bảo mật](security-audit/07-security-checklist.md); build xanh không thay chấp nhận rủi ro hoặc nghiệm thu production.

## 7. Thuật ngữ, khác biệt tài liệu và giới hạn

| Thuật ngữ | Giải thích trong QLCD |
| --- | --- |
| API / endpoint | Cổng HTTP để web đọc/ghi, ví dụ POST `/api/v1/activities`. |
| DTO / contract | Hình dạng dữ liệu trao đổi; tên/trường/kiểu và envelope phải thống nhất giữa client/controller/handler. |
| Command / query / handler | Yêu cầu ghi / yêu cầu đọc / lớp xử lý yêu cầu; MediatR tìm handler đăng ký trong Application. |
| Entity / DbSet / DbContext | Đối tượng mô hình / tập entity EF truy vấn / phiên làm việc theo dõi và lưu thay đổi. Entity không tự chứng minh schema DB thực đã được cập nhật. |
| Migration / snapshot | Bước nâng model/schema có phiên bản / bản mô tả model EF tại mốc cuối để so chênh lệch. |
| Transaction / rollback | Nhóm ghi cùng thành công hoặc cùng bị hủy. SQL transaction không tự bao trùm file PDF đã upload ở request trước. |
| Concurrency / Version | Phát hiện người khác sửa trước hoặc khóa xử lý song song; không âm thầm ghi đè trạng thái cũ. |
| Idempotency | Gửi lại thao tác không tạo thêm tác dụng phụ ngoài quy tắc cho phép, như Receive lặp hợp lệ. |
| Scope | Tập đơn vị/đối tượng được phép quản lý, khác với role cho phép dùng một chức năng. |
| SSR / hydration | Server tạo HTML ban đầu / React gắn state và tương tác vào HTML đó trong trình duyệt; DOM bị extension sửa trước bước này có thể gây mismatch. |
| OTP / 2FA / MFA | Mã dùng một lần / xác thực hai yếu tố / nhiều yếu tố. Trong ứng dụng: mật khẩu và Authenticator; kiểm mã mới/chống dùng lại tại backend. |
| CSRF / HttpOnly / same origin | Chống request ghi giả mạo / JavaScript không đọc được cookie phiên / web và API cùng origin để gửi cookie và thực thi chính sách. |
| SSR / hydration | Server sinh HTML trước / React gắn hành vi tương tác vào HTML đó; DOM thay đổi trước bước này có thể gây mismatch. |
| Soft delete / lifecycle | Cờ ẩn dữ liệu thay xóa vật lý / quy trình ngừng và khôi phục. Đơn vị hiện dùng trạng thái ngừng, không tiếp tục soft-delete tùy tiện. |
| Fixture / smoke / regression | Dữ liệu-môi trường thử riêng / kiểm luồng cốt lõi / kiểm chức năng cũ vẫn chạy sau thay đổi. |

### Chỗ đã đối chiếu nhưng cần đọc đúng mốc

| Bằng chứng | Khác biệt/giới hạn và cách xử lý khi nhận việc |
| --- | --- |
| PROJECT_OVERVIEW mục quyền CDBP nói chuyển khi cả hai đầu trong phạm vi; MemberChangeService.RequireSource/RequireReceiver, docs/business/MEMBER_LIFECYCLE.md tách nguồn và đích. | Với workflow mới, theo quyền từng action và scope nguồn/đích; không áp mô tả chuyển tức thời cũ làm quy tắc mới. Đây là điểm tài liệu cần chủ nghiệp vụ xác nhận cách viết thống nhất; không sửa nghiệp vụ trong khảo sát. |
| PROJECT_AUDIT ngày 25/11 còn liệt kê phê duyệt/chuyển ngoài cần chốt; source và MEMBER_LIFECYCLE đã có adapter Union. | Phân biệt “đã có code” với “đã nghiệm thu nghiệp vụ”. Lịch sử audit không phải danh sách chức năng hiện tại duy nhất. |
| README còn mẹo đổi locale khi smoke lỗi decimal; Activity/Finance/Welfare command đã có ParseLimitsInInvariantCulture và DecimalValidationCultureTests. | Mẹo là ghi nhận đợt cũ; cần chạy lại test để kết luận môi trường hiện tại, không dùng đổi locale thay sửa validation đúng. |
| TASK_TRACKER/MEMBER_LIFECYCLE ghi migration chưa áp dữ liệu thật ở mốc phát triển. | Tình trạng database là theo từng môi trường và từng lần vận hành; khảo sát này không kết nối để xác nhận lại, không sửa bằng suy luận. |
| Entity HoatDongCongDoan có MaQRCode; mã upload và storage có kiểm PDF. | Sự hiện diện trường không chứng minh đã có phân hệ điểm danh QR hoàn chỉnh hoặc xuất Excel/PDF tổng quát. Chưa xác minh được các chức năng đó trong route/controller khảo sát. |

### Câu hỏi cần chủ sở hữu và phần chưa xác minh

- Adapter Union đã triển khai; mô hình một nhân sự với ba tư cách tổ chức độc lập, tự phục vụ cá nhân và quyền export lịch sử chưa được coi là đã có. Chủ nghiệp vụ cần chốt actor, vòng đời và phạm vi trước khi mở rộng.
- Cần xác nhận thang điểm/xếp loại, biểu mẫu báo cáo chính thức và phạm vi nghiệm thu quy trình chuyển ra ngoài; mã xử lý có thật không thay quyết định phê duyệt nghiệp vụ.
- Chưa kiểm runtime trong lượt này: dữ liệu thực, cấu hình/key ring, phiên/MFA, SQL schema hiện hành, ingress/TLS, ClamAV, backup/restore, tải lớn, zoom/thiết bị/screen reader. Không đọc appsettings.Local, secret, backup hoặc hồ sơ cá nhân.
- Khảo sát phủ cấu trúc toàn repository và điểm vào mọi phân hệ nêu trên; bốn luồng đại diện được lần sâu. Không phải review từng dòng, kiểm toán bảo mật mới hay chứng nhận mọi endpoint đúng. Phát hiện mới cần có bằng chứng/fixture và review riêng; không tự sửa nghiệp vụ ngoài yêu cầu tài liệu.

Trước thay đổi lớn, quay lại câu hỏi: **trang nào gọi hàm nào, ai được phép, handler đọc/ghi bảng nào, thất bại có để lại dữ liệu dở dang không, test nào chứng minh?** Nếu chưa trả lời đủ, tiếp tục lần theo các file trong luồng tương tự trước khi viết code.

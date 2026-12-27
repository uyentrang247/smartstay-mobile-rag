// Vẽ ERD và 2 sơ đồ tuần tự thành file SVG. Muốn sửa sơ đồ thì sửa dữ liệu trong file này rồi chạy lại:
//   node docs/yen/so-do/ve-so-do.js
const fs = require('fs');
const path = require('path');

const INK = '#1f2937', SOFT = '#6b7280', LINE = '#475569', GREEN = '#1b6b50';
const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const text = (x, y, s, o = {}) =>
  `<text x="${x}" y="${y}" font-size="${o.size ?? 15}" fill="${o.fill ?? INK}" text-anchor="${o.anchor ?? 'start'}"` +
  `${o.bold ? ' font-weight="700"' : ''}${o.italic ? ' font-style="italic"' : ''}>${esc(s)}</text>`;
const rect = (x, y, w, h, o = {}) =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${o.r ?? 0}" fill="${o.fill ?? '#fff'}" stroke="${o.stroke ?? 'none'}"` +
  `${o.dash ? ` stroke-dasharray="${o.dash}"` : ''} stroke-width="${o.sw ?? 1.3}"/>`;
const poly = (points, o = {}) =>
  `<polyline points="${points.map((p) => p.join(',')).join(' ')}" fill="none" stroke="${o.stroke ?? LINE}" stroke-width="${o.sw ?? 1.6}"` +
  `${o.dash ? ' stroke-dasharray="7 5"' : ''}/>`;

function save(name, width, height, body) {
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}" ` +
    `font-family="Segoe UI, Arial, sans-serif">${rect(0, 0, width, height)}${body.join('\n')}</svg>\n`;
  fs.writeFileSync(path.join(__dirname, name), svg);
  console.log(name, width, height);
}

// ---------------------------------------------------------------- ERD
function erd() {
  const W = 290, HEAD = 34, ROW = 25;
  const col = (i) => 40 + i * 385;
  // Mỗi cột: "Tên|kiểu|nhãn". Nhãn: PK, FK, UQ (không trùng).
  const tables = {
    Notifications: [0, 90, ['Id|INTEGER|PK', 'UserId|INTEGER|FK', 'Title|TEXT', 'Message|TEXT', 'TargetType|TEXT', 'TargetId|INTEGER', 'IsRead|INTEGER']],
    EmailLogs: [0, 385, ['Id|INTEGER|PK', 'UserId|INTEGER', 'Recipient|TEXT', 'Subject|TEXT', 'Status|TEXT', 'Error|TEXT ?']],
    Landmarks: [0, 650, ['Id|INTEGER|PK', 'Name|TEXT', 'Latitude|REAL', 'Longitude|REAL']],
    Users: [1, 90, ['Id|INTEGER|PK', 'FullName|TEXT', 'Phone|TEXT|UQ', 'Email|TEXT|UQ', 'PasswordHash|TEXT', 'Role|TEXT', 'LandlordId|INTEGER ?']],
    TenantProfiles: [1, 400, ['Id|INTEGER|PK', 'UserId|INTEGER|FK UQ', 'CitizenId|TEXT', 'CitizenFrontPath|TEXT ?', 'CitizenBackPath|TEXT ?']],
    Hostels: [2, 90, ['Id|INTEGER|PK', 'LandlordId|INTEGER|FK UQ', 'Name|TEXT', 'Address|TEXT', 'Phone|TEXT', 'Latitude|REAL', 'Longitude|REAL', 'ElectricityPrice|DECIMAL', 'WaterPrice|DECIMAL', 'ServiceFee|DECIMAL']],
    TenancyContracts: [2, 455, ['Id|INTEGER|PK', 'LandlordId|INTEGER|FK', 'RoomId|INTEGER|FK', 'TenantId|INTEGER|FK', 'StartDate|DATETIME', 'EndDate|DATETIME', 'Rent|DECIMAL', 'Deposit|DECIMAL', 'Status|TEXT']],
    ContractMembers: [2, 800, ['Id|INTEGER|PK', 'ContractId|INTEGER|FK', 'FullName|TEXT', 'CitizenId|TEXT', 'Phone|TEXT', 'CitizenFrontPath|TEXT ?', 'CitizenBackPath|TEXT ?']],
    Rooms: [3, 90, ['Id|INTEGER|PK', 'HostelId|INTEGER|FK UQ¹', 'Code|TEXT|UQ¹', 'Floor|INTEGER', 'Area|DECIMAL', 'Rent|DECIMAL', 'Deposit|DECIMAL', 'Capacity|INTEGER', 'Amenities|TEXT', 'Status|TEXT']],
    MeterReadings: [3, 520, ['Id|INTEGER|PK', 'ContractId|INTEGER|FK UQ²', 'Year|INTEGER|UQ²', 'Month|INTEGER|UQ²', 'OldElectricity|INTEGER', 'NewElectricity|INTEGER', 'OldWater|INTEGER', 'NewWater|INTEGER']],
    Invoices: [3, 830, ['Id|INTEGER|PK', 'ContractId|INTEGER|FK UQ³', 'MeterReadingId|INTEGER|FK', 'Code|TEXT|UQ', 'Year|INTEGER|UQ³', 'Month|INTEGER|UQ³', 'Total|DECIMAL', 'Status|TEXT', 'PaidAt|DATETIME ?']],
    RoomImages: [4, 90, ['Id|INTEGER|PK', 'RoomId|INTEGER|FK', 'Path|TEXT', 'SortOrder|INTEGER']],
    MaintenanceTickets: [4, 440, ['Id|INTEGER|PK', 'ContractId|INTEGER|FK', 'TenantId|INTEGER', 'Category|TEXT', 'Description|TEXT', 'Status|TEXT', 'ResolutionNote|TEXT ?']],
    MaintenanceImages: [4, 740, ['Id|INTEGER|PK', 'TicketId|INTEGER|FK', 'Path|TEXT']],
    KnowledgeDocuments: [0, 1230, ['Id|INTEGER|PK', 'LandlordId|INTEGER', 'Title|TEXT', 'Category|TEXT', 'SourceFileName|TEXT', 'ChunkStrategy|TEXT', 'Version|INTEGER', 'Status|TEXT', 'RawContent|TEXT', 'ChunkCount|INTEGER', 'CreatedAt|TEXT']],
    KnowledgeChunks: [1, 1230, ['Id|INTEGER|PK', 'DocumentId|INTEGER|FK', 'LandlordId|INTEGER', 'ChunkIndex|INTEGER', 'HeadingPath|TEXT', 'Content|TEXT', 'ParentContent|TEXT', 'TokenEstimate|INTEGER', 'EmbeddingModel|TEXT', 'EmbeddingDimension|INTEGER', 'EmbeddingBlob|BLOB ?', 'IsActive|INTEGER']],
    KnowledgeChunksFts: [2, 1230, ['rowid|= Chunks.Id', 'HeadingPath|TEXT', 'Content|TEXT']],
    RagChatHistory: [3, 1230, ['Id|INTEGER|PK', 'LandlordId|INTEGER', 'TenantId|INTEGER', 'Question|TEXT', 'Answer|TEXT', 'Provider|TEXT', 'LatencyMs|INTEGER', 'CacheHit|INTEGER', 'CitationsJson|TEXT', 'CreatedAt|TEXT']],
    RagUnansweredQuestions: [4, 1230, ['Id|INTEGER|PK', 'LandlordId|INTEGER', 'TenantId|INTEGER ?', 'Question|TEXT', 'Reason|TEXT', 'CreatedAt|TEXT']],
  };
  const mine = ['TenantProfiles', 'TenancyContracts', 'ContractMembers', 'MaintenanceTickets', 'MaintenanceImages', 'EmailLogs'];
  const isRag = (n) => /^(Knowledge|Rag)/.test(n);
  const L = (n) => col(tables[n][0]), R = (n) => L(n) + W, T = (n) => tables[n][1], B = (n) => T(n) + HEAD + tables[n][2].length * ROW;
  const out = [text(40, 46, 'Sơ đồ ERD – SmartStay (SQLite)', { size: 26, bold: true })];

  // Ký hiệu chân chim: phía "một" là 1 gạch, phía "nhiều" là chân chim, phía "0 hoặc 1" là vòng tròn và 1 gạch.
  // (dx, dy) là hướng đi từ bảng ra ngoài.
  const one = ([x, y], dx, dy) => poly([[x + dx * 11 - dy * 7, y + dy * 11 - dx * 7], [x + dx * 11 + dy * 7, y + dy * 11 + dx * 7]]);
  const many = ([x, y], dx, dy) => [-8, 0, 8].map((k) => poly([[x + dx * 15, y + dy * 15], [x + dy * k, y + dx * k]])).join('');
  const zeroOne = (p, dx, dy) => one(p, dx, dy) + `<circle cx="${p[0] + dx * 20}" cy="${p[1] + dy * 20}" r="5" fill="#fff" stroke="${LINE}" stroke-width="1.6"/>`;
  const dir = (a, b) => [Math.sign(b[0] - a[0]), Math.sign(b[1] - a[1])];
  const rel = (points, end = many, dash = false) => {
    const last = points.length - 1;
    out.push(poly(points, { dash }), one(points[0], ...dir(points[0], points[1])), end(points[last], ...dir(points[last], points[last - 1])));
  };
  const down = (a, b, end) => rel([[L(a) + W / 2, B(a)], [L(a) + W / 2, T(b)]], end);

  rel([[L('Users'), 170], [R('Notifications'), 170]]);
  rel([[L('Users'), 260], [L('Users') - 48, 260], [L('Users') - 48, 450], [R('EmailLogs'), 450]], many, true);
  down('Users', 'TenantProfiles', zeroOne);
  rel([[R('Users'), 150], [L('Hostels'), 150]], zeroOne);
  rel([[R('Users'), 210], [R('Users') + 62, 210], [R('Users') + 62, 526], [L('TenancyContracts'), 526]]);
  rel([[R('Users'), 250], [R('Users') + 34, 250], [R('Users') + 34, 576], [L('TenancyContracts'), 576]]);
  out.push(text(R('Users') + 66, 519, 'chủ', { size: 13, fill: SOFT }), text(R('Users') + 38, 569, 'khách', { size: 13, fill: SOFT }));
  rel([[R('Hostels'), 150], [L('Rooms'), 150]]);
  rel([[R('Rooms'), 150], [L('RoomImages'), 150]]);
  rel([[L('Rooms'), 340], [L('Rooms') - 60, 340], [L('Rooms') - 60, 472], [R('TenancyContracts'), 472]]);
  rel([[R('TenancyContracts'), 500], [L('MaintenanceTickets'), 500]]);
  rel([[R('TenancyContracts'), 570], [L('MeterReadings'), 570]]);
  rel([[R('TenancyContracts'), 650], [R('TenancyContracts') + 48, 650], [R('TenancyContracts') + 48, 900], [L('Invoices'), 900]]);
  down('TenancyContracts', 'ContractMembers');
  down('MeterReadings', 'Invoices', zeroOne);
  down('MaintenanceTickets', 'MaintenanceImages');

  out.push(rect(20, 1145, col(4) + W, 435, { fill: '#f8fafc', stroke: '#cbd5e1', r: 10 }),
    text(40, 1178, 'Bảng của phần Hỏi đáp RAG', { size: 19, bold: true }),
    text(40, 1203, 'Tạo bằng SQL trong RagVectorStore, không nằm trong AppDbContext. LandlordId và TenantId là tham chiếu tới Users, không khai báo khóa ngoại.', { fill: SOFT }));
  rel([[R('KnowledgeDocuments'), 1310], [L('KnowledgeChunks'), 1310]]);
  rel([[R('KnowledgeChunks'), 1277], [L('KnowledgeChunksFts'), 1277]], one, true);

  for (const [name, [c, y, cols]] of Object.entries(tables)) {
    const x = col(c), h = B(name) - y, color = isRag(name) ? '#6d4bb3' : mine.includes(name) ? GREEN : '#2f5d8a';
    out.push(rect(x, y, W, h, { stroke: color, r: 4 }), rect(x, y, W, HEAD, { fill: color, r: 4 }), text(x + 12, y + 23, name, { size: 17, bold: true, fill: '#fff' }));
    cols.forEach((item, i) => {
      const [field, type, tag] = item.split('|'), ty = y + HEAD + i * ROW + 18;
      if (i) out.push(poly([[x, y + HEAD + i * ROW], [x + W, y + HEAD + i * ROW]], { stroke: '#e5e7eb', sw: 1 }));
      if (tag) out.push(text(x + 10, ty, tag, { size: 12, bold: true, fill: color }));
      out.push(text(x + 68, ty, field, { bold: tag === 'PK' }), text(x + W - 10, ty, type, { size: 12, anchor: 'end', fill: SOFT }));
    });
  }

  // Chú thích
  const nx = 40, ny = 845;
  out.push(rect(nx - 20, ny - 5, 705, 275, { fill: '#fffdf5', stroke: '#e5d9a8', r: 10 }), text(nx, ny + 23, 'Chú thích', { size: 18, bold: true }));
  [[GREEN, 'Hợp đồng và báo hỏng'], ['#2f5d8a', 'Tài khoản, phòng, hóa đơn'], ['#6d4bb3', 'RAG']].forEach(([c, s], i) => {
    const x = nx + [0, 215, 450][i];
    out.push(rect(x, ny + 38, 16, 16, { fill: c }), text(x + 23, ny + 52, s));
  });
  [
    'PK: khóa chính.  FK: khóa ngoại.  UQ: không được trùng.  ?: được để trống.',
    'UQ¹: HostelId + Code.  UQ², UQ³: ContractId + Year + Month (mỗi hợp đồng 1 bản ghi mỗi tháng).',
    'Gạch đứng: một.  Vòng tròn + gạch: không hoặc một.  Chân chim: nhiều.',
    'Nét đứt: liên kết trong code, không khai báo khóa ngoại.',
    'Không vẽ đường: Users.LandlordId và MaintenanceTickets.TenantId (đều trỏ tới Users.Id).',
    'Mọi bảng phía trên còn có CreatedAt, UpdatedAt ? và IsDeleted (kế thừa BaseEntity).',
    'Landmarks là bảng tra cứu mốc bản đồ, không liên kết bảng nào.',
  ].forEach((s, i) => out.push(text(nx, ny + 84 + i * 26, s)));

  save('erd.svg', col(4) + W + 40, 1600, out);
  return tables;
}

// ---------------------------------------------------------------- Sơ đồ tuần tự
function sequence(file, title, actors, steps, gap) {
  const X = (i) => 105 + i * gap, width = X(actors.length - 1) + 125;
  const body = [], frames = [], back = [];
  let y = 165, n = 0;
  const wrap = (s) => s.split('\n');
  for (const step of steps) {
    const [kind, ...a] = step;
    if (kind === 'msg' || kind === 'ret') {
      const [from, to, label] = a, lines = wrap(label), d = to > from ? 1 : -1, no = kind === 'msg' ? `${++n}. ` : '';
      y += lines.length * 18 + 8;
      const mid = (X(from) + X(to)) / 2;
      lines.forEach((s, i) => {
        const yy = y - 7 - (lines.length - 1 - i) * 18, str = (i ? '' : no) + s, w = str.length * 7.4 + 8;
        body.push(rect(mid - w / 2, yy - 14, w, 18, { fill: '#ffffff' }), text(mid, yy, str, { anchor: 'middle', size: 14, fill: kind === 'ret' ? '#374151' : INK }));
      });
      body.push(poly([[X(from) + d * 5, y], [X(to) - d * 6, y]], { dash: kind === 'ret' }),
        `<polygon points="${X(to) - d * 5},${y} ${X(to) - d * 16},${y - 5} ${X(to) - d * 16},${y + 5}" fill="${LINE}"/>`);
      y += 16;
    } else if (kind === 'self') {
      const [at, label, left] = a, lines = wrap(label), d = left ? -1 : 1, h = Math.max(22, lines.length * 18 + 2);
      y += 12;
      body.push(poly([[X(at) + d * 5, y], [X(at) + d * 30, y], [X(at) + d * 30, y + h], [X(at) + d * 7, y + h]]),
        `<polygon points="${X(at) + d * 5},${y + h} ${X(at) + d * 15},${y + h - 5} ${X(at) + d * 15},${y + h + 5}" fill="${LINE}"/>`);
      const no = `${++n}. `;
      lines.forEach((s, i) => {
        const str = (i ? '' : no) + s, w = str.length * 7.3 + 6, tx = X(at) + d * 37, ty = y + 15 + i * 18;
        body.push(rect(left ? tx - w : tx - 2, ty - 14, w, 18), text(tx, ty, str, { size: 14, anchor: left ? 'end' : 'start' }));
      });
      y += h + 14;
    } else if (kind === 'frame') {
      const [type, cond, from, to, color] = a;
      y += 14;
      const inset = 9 * frames.filter((q) => !q.end).length; // khung con thụt vào trong khung cha
      frames.push({ type, cond, x: X(from) - 92 + inset, w: X(to) - X(from) + 184 - 2 * inset, y, color: color ?? '#94a3b8', elses: [] });
      const f = frames[frames.length - 1];
      body.push(`<path d="M${f.x},${y} h64 v16 l-9,9 h-55 z" fill="#e2e8f0" stroke="${f.color}"/>`, text(f.x + 9, y + 18, type, { size: 14, bold: true }));
      const w = cond.length * 7.6 + 12;
      body.push(rect(f.x + 70, y + 4, w, 20), text(f.x + 74, y + 19, `[${cond}]`, { size: 14, bold: true, fill: '#334155' }));
      y += 30;
    } else if (kind === 'else') {
      const f = [...frames].reverse().find((q) => !q.end);
      y += 6;
      body.push(poly([[f.x, y], [f.x + f.w, y]], { dash: true, stroke: f.color }), rect(f.x + 8, y + 4, a[0].length * 7.6 + 14, 20), text(f.x + 12, y + 19, `[${a[0]}]`, { size: 14, bold: true, fill: '#334155' }));
      y += 28;
    } else if (kind === 'end') {
      const f = [...frames].reverse().find((q) => !q.end);
      y += 6;
      f.end = y;
      back.push(rect(f.x, f.y, f.w, y - f.y, { stroke: f.color, fill: 'none', sw: 1.5 }));
      y += 12;
    } else if (kind === 'note') {
      const [from, to, label] = a, lines = wrap(label), h = lines.length * 19 + 12, x = X(from) - 80, w = X(to) - X(from) + 160;
      y += 8;
      body.push(rect(x, y, w, h, { fill: '#fff8db', stroke: '#e0c766', r: 3 }));
      lines.forEach((s, i) => body.push(text(x + w / 2, y + 20 + i * 19, s, { anchor: 'middle', size: 14 })));
      y += h + 12;
    }
  }
  const bottom = y + 14;
  const head = [text(30, 44, title, { size: 25, bold: true })];
  actors.forEach(([name, sub, color], i) => {
    const w = gap - 16;
    head.push(poly([[X(i), 128], [X(i), bottom]], { dash: true, stroke: '#9ca3af', sw: 1.2 }));
    head.push(rect(X(i) - w / 2, 70, w, 58, { fill: color ?? '#2f5d8a', r: 6 }), text(X(i), 95, name, { anchor: 'middle', bold: true, fill: '#fff', size: 14 }), text(X(i), 115, sub, { anchor: 'middle', fill: '#e5e7eb', size: 12 }));
  });
  save(file, width, bottom + 26, [...head, ...back, ...body]);
}

const APP = GREEN, DATA = '#8a5a1f', PERSON = '#4b5563';

function contractSequence() {
  const [U, V, M, R, C, S, F, D, E] = [0, 1, 2, 3, 4, 5, 6, 7, 8];
  sequence('tuan-tu-tao-hop-dong.svg', 'Sơ đồ tuần tự 1 – Tạo hợp đồng và tự cấp tài khoản cho khách', [
    ['Chủ trọ', 'người dùng', PERSON], ['CreateContractView', 'View', APP], ['CreateContractViewModel', 'ViewModel', APP], ['ContractRepository', 'Repository', APP],
    ['ContractsController', 'API'], ['ContractService', 'nghiệp vụ'], ['CccdStorageService', 'thư mục riêng tư', DATA], ['SQLite', 'AppDbContext', DATA], ['SMTP', 'email', DATA],
  ], [
    ['msg', U, V, 'Nhập form, chụp 2 ảnh CCCD'],
    ['self', V, 'Kiểm tra từng ô (contract_rules)'],
    ['msg', V, M, 'submit(...)'],
    ['self', M, 'Đủ phòng và 2 ảnh? isSaving = true'],
    ['msg', M, R, 'create(...)'],
    ['msg', R, C, 'POST /api/contracts\n(JWT, multipart)'],
    ['note', C, C, 'JWT: Role = LANDLORD\nThiếu token: 401\nSai vai trò: 403'],
    ['msg', C, S, 'CreateAsync(landlordId)'],
    ['self', S, 'Kiểm tra lại toàn bộ dữ liệu. Sai: trả 400'],
    ['msg', S, F, 'SaveAsync(2 ảnh)'],
    ['self', F, 'Tối đa 5MB, đúng JPG/PNG,\ntên file ngẫu nhiên'],
    ['ret', F, S, 'tên 2 file'],
    ['frame', 'alt', 'Mọi bước đều đúng (tất cả nằm trong 1 transaction)', S, D],
    ['msg', S, D, 'BEGIN TRANSACTION'],
    ['msg', S, D, 'Phòng có đúng của chủ trọ này? Đã có HĐ ACTIVE chưa?'],
    ['msg', S, D, 'UPDATE Rooms SET Status = OCCUPIED WHERE Status = AVAILABLE'],
    ['ret', D, S, 'số dòng đổi được (0 dòng: 409, người khác vừa lấy phòng)'],
    ['msg', S, D, 'Tìm Users theo SĐT'],
    ['frame', 'alt', 'SĐT chưa có', S, D],
    ['self', S, 'Tạo mật khẩu tạm ngẫu nhiên, băm bằng BCrypt'],
    ['msg', S, D, 'INSERT Users (Role = TENANT)'],
    ['else', 'SĐT đã có'],
    ['self', S, 'Kiểm tra là khách, đúng CCCD, không còn HĐ ACTIVE'],
    ['msg', S, D, 'Dùng lại tài khoản cũ, ẩn thông báo của HĐ cũ'],
    ['end'],
    ['msg', S, D, 'CCCD có đang đứng tên HĐ ACTIVE khác không?'],
    ['msg', S, D, 'Lưu TenantProfiles, TenancyContracts, MeterReadings (tháng 0)'],
    ['msg', S, D, 'COMMIT'],
    ['else', 'Lỗi ở bất kỳ bước nào'],
    ['msg', S, D, 'ROLLBACK'],
    ['msg', S, F, 'Xóa 2 ảnh vừa lưu'],
    ['ret', S, C, '400 / 403 / 404 / 409'],
    ['end'],
    ['msg', S, E, 'Gửi email cho khách, khách mới kèm mật khẩu tạm\n(sau COMMIT nên email lỗi không làm mất hợp đồng)'],
    ['msg', S, D, 'INSERT EmailLogs (kết quả gửi)'],
    ['ret', S, C, 'CreateContractResult'],
    ['ret', C, R, '201 Created'],
    ['ret', R, M, 'kết quả'],
    ['ret', M, V, 'notifyListeners()'],
    ['ret', V, U, 'Báo đã tạo hợp đồng'],
    ['note', U, M, 'Mật khẩu tạm chỉ hiện trên màn hình, 1 lần duy nhất,\nkhi email chưa gửi được.'],
  ], 212);
}

function ragSequence() {
  const [U, V, M, R, C, S, K, H, D, L] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
  sequence('tuan-tu-hoi-dap-rag.svg', 'Sơ đồ tuần tự 2 – Hỏi đáp nội quy bằng RAG và Redis cache', [
    ['Khách thuê', 'người dùng', PERSON], ['ChatView', 'View', APP], ['ChatViewModel', 'ViewModel', APP], ['ChatRepository', 'Repository', APP],
    ['QuestionsController', 'API'], ['RagAskService', 'điều phối RAG'], ['Redis', 'bộ nhớ đệm', DATA], ['HybridRetriever', '+ RerankerService'], ['SQLite', 'hợp đồng + nội quy', DATA], ['LLM', 'NVIDIA/Gemini/Ollama', DATA],
  ], [
    ['msg', U, V, 'Gõ câu hỏi, bấm gửi'],
    ['msg', V, M, 'sendQuestion(text)'],
    ['self', M, 'isSending = true, hiện "đang trả lời"'],
    ['msg', M, R, 'ask(question)'],
    ['msg', R, C, 'POST /api/rag/ask\n(JWT)'],
    ['note', C, C, 'Khách không có HĐ\nACTIVE bị chặn: 403'],
    ['msg', C, S, 'AskAsync(userId)'],
    ['msg', S, D, 'Lấy HĐ ACTIVE của khách, từ đó biết LandlordId và phiên bản nội quy'],
    ['self', S, 'QueryRouter: phân loại câu hỏi'],
    ['frame', 'alt', 'Chào hỏi, câu tấn công prompt hoặc hỏi về phòng của mình', C, L],
    ['ret', S, C, 'Trả lời ngay'],
    ['note', S, D, 'Không gọi LLM. Câu hỏi về phòng được trả lời bằng dữ liệu hợp đồng.'],
    ['else', 'Hỏi nội quy'],
    ['msg', S, K, 'GET rag:ans:{landlordId}\n:{phiên bản}:{SHA256(câu hỏi)}'],
    ['frame', 'alt', 'Có trong cache', C, L],
    ['ret', K, S, 'câu trả lời đã lưu'],
    ['msg', S, D, 'Lưu RagChatHistory (CacheHit = 1)'],
    ['ret', S, C, 'cacheHit = true'],
    ['else', 'Chưa có trong cache'],
    ['msg', S, H, 'RetrieveAsync (lấy 15 đoạn)'],
    ['msg', H, D, 'Tìm từ khóa FTS5\nvà tìm vector bge-m3'],
    ['ret', D, H, 'đoạn nội quy của đúng\nchủ trọ này'],
    ['self', H, 'Trộn 2 kết quả bằng RRF, chấm điểm lại,\ngiữ tối đa 4 đoạn có điểm từ 0,35'],
    ['ret', H, S, '0 đến 4 đoạn nội quy'],
    ['note', S, L, 'Chưa đủ bằng chứng: có thể nhờ LLM viết lại câu hỏi rồi tìm lại 1 lần.'],
    ['frame', 'alt', 'Vẫn không đủ bằng chứng', C, L],
    ['msg', S, D, 'Lưu RagUnansweredQuestions'],
    ['ret', S, C, '"Nội quy chưa có\nthông tin này"'],
    ['else', 'Đủ bằng chứng'],
    ['msg', S, L, 'Câu hỏi + các đoạn nội quy'],
    ['ret', L, S, 'câu trả lời (LLM lỗi: ghép trực tiếp từ đoạn nội quy)'],
    ['self', S, 'AnswerVerifier: câu trả lời có khớp nội quy không?'],
    ['msg', S, D, 'Lưu RagChatHistory (kèm trích dẫn)'],
    ['msg', S, K, 'SET, hết hạn sau 24 giờ\n(chỉ khi khớp nội quy)'],
    ['ret', S, C, 'câu trả lời\n+ trích dẫn'],
    ['end'], ['end'], ['end'],
    ['ret', C, R, '200 OK'],
    ['ret', R, M, 'AskResponse'],
    ['ret', M, V, 'notifyListeners()'],
    ['ret', V, U, 'Hiện câu trả lời\nvà trích dẫn'],
    ['note', S, L, 'Redis tắt: hệ thống dùng bộ nhớ đệm trong RAM hoặc chạy đủ các bước, không báo lỗi.\nChủ trọ đăng nội quy mới: phiên bản tăng, khóa cache đổi nên không dùng lại câu trả lời cũ.'],
  ], 200);
}

module.exports = { erd };
if (require.main === module) {
  erd();
  contractSequence();
  ragSequence();
}

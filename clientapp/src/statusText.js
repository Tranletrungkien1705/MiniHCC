// Words for the status codes the server stores.
const WORDS = {
  ticketStatus: { OPEN: 'Mới mở', IN_PROGRESS: 'Đang xử lý', ESCALATED: 'Đã chuyển cấp', RESOLVED: 'Đã giải quyết', CLOSED: 'Đã đóng' },
  callBackStatus: { PENDING: 'Chờ gọi', ASSIGNED: 'Đã giao', COMPLETED: 'Đã gọi', REJECTED: 'Từ chối' },
  stageStatus: { TiepNhan: 'Tiếp nhận', DangSuaChua: 'Đang sửa chữa', ChoPhuTung: 'Chờ phụ tùng', KiemTraCL: 'Kiểm tra CL', SanSangGiao: 'Sẵn sàng giao', DaGiaoXe: 'Đã giao xe' },
  reqMemberRegisterStatus: { P: 'Chờ duyệt', A1: 'Đã duyệt cấp 1', A2: 'Đã duyệt cấp 2', F: 'Đã cấp thẻ', C: 'Đã hủy' },
  zaloCpnStatus: { P: 'Nháp', A: 'Đang chạy', F: 'Hoàn tất' },
};
export const statusText = (field, v) => WORDS[field][v] || v || '—';

export const MASTER_DEFINITIONS = {
  dealers: {
    key: 'dealers',
    label: 'Đại lý VinaCore (MstDealer)',
    shortLabel: 'Đại lý VinaCore',
    idField: 'dealerCode',
    columns: [
      { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
      { key: 'dealerName', header: 'Tên Đại lý' },
      { key: 'region', header: 'Khu vực', nowrap: true },
      { key: 'provinceName', header: 'Tỉnh/TP', nowrap: true },
      { key: 'hotline', header: 'Hotline', nowrap: true },
      { key: 'serviceBayCount', header: 'Khoang Xưởng', numeric: true },
      { key: 'managerName', header: 'Giám đốc / Quản lý' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'dealerCode', label: 'Mã Đại lý', required: true, createOnly: true },
      { name: 'dealerName', label: 'Tên Đại lý', required: true },
      { name: 'region', label: 'Khu vực', type: 'select', options: ['Miền Bắc', 'Miền Trung', 'Miền Nam'] },
      { name: 'provinceName', label: 'Tỉnh/Thành phố', required: true },
      { name: 'hotline', label: 'Hotline', required: true },
      { name: 'serviceBayCount', label: 'Số khoang sửa chữa', type: 'number', defaultValue: 16 },
      { name: 'managerName', label: 'Người phụ trách', required: true },
      { name: 'email', label: 'Email CSKH', required: true },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'dealer-locations': {
    key: 'dealer-locations',
    label: 'Điểm bán hàng 3S/2S (MstDealerLocation)',
    shortLabel: 'Điểm bán hàng',
    idField: 'dealerLocationCode',
    columns: [
      { key: 'dealerLocationCode', header: 'Mã Điểm BH', nowrap: true },
      { key: 'dealerCode', header: 'Mã ĐL', nowrap: true },
      { key: 'dealerLocationName', header: 'Tên Điểm bán hàng' },
      { key: 'dealerType', header: 'Chuẩn', nowrap: true },
      { key: 'dealerAddress', header: 'Địa chỉ' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'dealerLocationCode', label: 'Mã Điểm bán hàng', required: true, createOnly: true },
      { name: 'dealerCode', label: 'Mã Đại lý', required: true, defaultValue: 'VINACORE_HN' },
      { name: 'dealerLocationName', label: 'Tên Điểm bán hàng', required: true },
      { name: 'dealerType', label: 'Loại chuẩn', type: 'select', options: ['3S', '2S', '1S'] },
      { name: 'dealerAddress', label: 'Địa chỉ chi tiết', required: true },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'car-models': {
    key: 'car-models',
    label: 'Dòng xe VinaCore (MstCarModel)',
    shortLabel: 'Dòng xe VinaCore',
    idField: 'modelCode',
    columns: [
      { key: 'modelCode', header: 'Mã Model', nowrap: true },
      { key: 'modelName', header: 'Tên Dòng xe' },
      { key: 'tradeMarkName', header: 'Hiệu xe', nowrap: true },
      { key: 'segment', header: 'Phân khúc', nowrap: true },
      { key: 'flagComplaint', header: 'Theo dõi KN', render: (v) => (v ? 'Có' : 'Không') },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'modelCode', label: 'Mã Model', required: true, createOnly: true },
      { name: 'modelName', label: 'Tên Dòng xe', required: true },
      { name: 'tradeMarkCode', label: 'Mã Hiệu xe', defaultValue: 'VINACORE' },
      { name: 'tradeMarkName', label: 'Tên Hiệu xe', defaultValue: 'VinaCore' },
      { name: 'segment', label: 'Phân khúc', defaultValue: 'SUV' },
      { name: 'flagComplaint', label: 'Bật theo dõi Khiếu nại', type: 'checkbox', defaultValue: true },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'appointment-types': {
    key: 'appointment-types',
    label: 'Loại Lịch hẹn (MstAppointmentType)',
    shortLabel: 'Loại Lịch hẹn',
    idField: 'appointmentType',
    columns: [
      { key: 'appointmentType', header: 'Mã Loại hẹn', nowrap: true },
      { key: 'appointmentTypeName', header: 'Tên Loại lịch hẹn' },
      { key: 'defaultDurationMin', header: 'Thời lượng (phút)', numeric: true },
      { key: 'remark', header: 'Ghi chú' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'appointmentType', label: 'Mã Loại hẹn', required: true, createOnly: true },
      { name: 'appointmentTypeName', label: 'Tên Loại hẹn', required: true },
      { name: 'defaultDurationMin', label: 'Thời lượng chuẩn (phút)', type: 'number', defaultValue: 60 },
      { name: 'remark', label: 'Ghi chú' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'complaint-groups': {
    key: 'complaint-groups',
    label: 'Nhóm Khiếu nại (MstComplaintGroupType)',
    shortLabel: 'Nhóm Khiếu nại',
    idField: 'complaintGroupType',
    columns: [
      { key: 'complaintGroupType', header: 'Mã Nhóm KN', nowrap: true },
      { key: 'complaintGroupTypeName', header: 'Tên Nhóm Khiếu nại' },
      { key: 'defaultSlaHours', header: 'Hạn xử lý chuẩn (giờ)', numeric: true },
      { key: 'remark', header: 'Ghi chú' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'complaintGroupType', label: 'Mã Nhóm KN', required: true, createOnly: true },
      { name: 'complaintGroupTypeName', label: 'Tên Nhóm KN', required: true },
      { name: 'defaultSlaHours', label: 'Thời hạn xử lý chuẩn (giờ)', type: 'number', defaultValue: 24 },
      { name: 'remark', label: 'Ghi chú' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'complaint-tags': {
    key: 'complaint-tags',
    label: 'Phân loại Khiếu nại (MstComplaintTag)',
    shortLabel: 'Tag Khiếu nại',
    idField: 'complaintTagCode',
    columns: [
      { key: 'complaintTagCode', header: 'Mã Tag KN', nowrap: true },
      { key: 'complaintTagName', header: 'Tên Tag Khiếu nại' },
      { key: 'severityWeight', header: 'Trọng số', numeric: true },
      { key: 'remark', header: 'Ghi chú' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'complaintTagCode', label: 'Mã Tag KN', required: true, createOnly: true },
      { name: 'complaintTagName', label: 'Tên Tag KN', required: true },
      { name: 'severityWeight', label: 'Trọng số nghiêm trọng (1-3)', type: 'number', defaultValue: 2 },
      { name: 'remark', label: 'Ghi chú' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'customer-sources': {
    key: 'customer-sources',
    label: 'Nguồn Khách hàng (MstCustomerSource)',
    shortLabel: 'Nguồn Khách hàng',
    idField: 'customerSourceCode',
    columns: [
      { key: 'customerSourceCode', header: 'Mã Nguồn', nowrap: true },
      { key: 'customerSourceName', header: 'Tên Nguồn Khách hàng' },
      { key: 'channelCategory', header: 'Kênh', nowrap: true },
      { key: 'remark', header: 'Ghi chú' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'customerSourceCode', label: 'Mã Nguồn', required: true, createOnly: true },
      { name: 'customerSourceName', label: 'Tên Nguồn', required: true },
      { name: 'channelCategory', label: 'Phân nhóm Kênh', defaultValue: 'Zalo OA' },
      { name: 'remark', label: 'Ghi chú' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'customer-tags': {
    key: 'customer-tags',
    label: 'Tag Khách hàng & Hạng thẻ (MstCustomerTag)',
    shortLabel: 'Tag Khách hàng',
    idField: 'customerTagCode',
    columns: [
      { key: 'customerTagCode', header: 'Mã Tag', nowrap: true },
      { key: 'customerTagName', header: 'Tên Nhãn / Hạng' },
      { key: 'badgeColor', header: 'Màu hiển thị', nowrap: true },
      { key: 'remark', header: 'Ghi chú' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'customerTagCode', label: 'Mã Tag', required: true, createOnly: true },
      { name: 'customerTagName', label: 'Tên Nhãn / Hạng', required: true },
      { name: 'badgeColor', label: 'Mã màu Hex', defaultValue: '#2563eb' },
      { name: 'remark', label: 'Ghi chú' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  trademarks: {
    key: 'trademarks',
    label: 'Hiệu xe (MstTradeMark)',
    shortLabel: 'Hiệu xe',
    idField: 'tradeMarkCode',
    columns: [
      { key: 'tradeMarkCode', header: 'Mã Hiệu xe', nowrap: true },
      { key: 'tradeMarkName', header: 'Tên Thương hiệu' },
      { key: 'countryOrigin', header: 'Xuất xứ' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Hoạt động' : 'Ngưng') }
    ],
    fields: [
      { name: 'tradeMarkCode', label: 'Mã Hiệu xe', required: true, createOnly: true },
      { name: 'tradeMarkName', label: 'Tên Thương hiệu', required: true },
      { name: 'countryOrigin', label: 'Xuất xứ', defaultValue: 'Hàn Quốc / Việt Nam' },
      { name: 'flagActive', label: 'Đang hoạt động', type: 'checkbox', defaultValue: true }
    ]
  },
  'sys-configs': {
    key: 'sys-configs',
    label: 'Cấu hình Hệ thống (MstSysConfig)',
    shortLabel: 'Cấu hình Hệ thống',
    idField: 'configKey',
    columns: [
      { key: 'configKey', header: 'Khóa Cấu hình', nowrap: true },
      { key: 'configGroup', header: 'Nhóm', nowrap: true },
      { key: 'configValue', header: 'Giá trị', nowrap: true },
      { key: 'description', header: 'Mô tả quy tắc' },
      { key: 'flagActive', header: 'Trạng thái', render: (v) => (v ? 'Bật' : 'Tắt') }
    ],
    fields: [
      { name: 'configKey', label: 'Khóa Cấu hình', required: true, createOnly: true },
      { name: 'configGroup', label: 'Nhóm cấu hình', defaultValue: 'HCC' },
      { name: 'configValue', label: 'Giá trị áp dụng', required: true },
      { name: 'description', label: 'Mô tả chi tiết', required: true },
      { name: 'flagActive', label: 'Kích hoạt', type: 'checkbox', defaultValue: true }
    ]
  }
};

export const MASTER_LIST = Object.values(MASTER_DEFINITIONS);

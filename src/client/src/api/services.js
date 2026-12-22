import api from './axios';

export const authApi = {
  login: (data) => api.post('/auth/login', data),
  register: (data) => api.post('/auth/register', data),
};

export const profileApi = {
  get: () => api.get('/profile'),
  update: (data) => api.put('/profile', data),
  changePassword: (data) => api.put('/profile/password', data),
};

export const usersApi = {
  getAll: (params) => api.get('/users', { params }),
  getById: (id) => api.get(`/users/${id}`),
  create: (data) => api.post('/users', data),
  update: (id, data) => api.put(`/users/${id}`, data),
  delete: (id) => api.delete(`/users/${id}`),
};

export const packagesApi = {
  getAll: (activeOnly = true) => api.get('/packages', { params: { activeOnly } }),
  getById: (id) => api.get(`/packages/${id}`),
  create: (data) => api.post('/packages', data),
  update: (id, data) => api.put(`/packages/${id}`, data),
  delete: (id) => api.delete(`/packages/${id}`),
};

export const bookingsApi = {
  getAll: (params) => api.get('/bookings', { params }),
  getMy: () => api.get('/bookings/my'),
  getById: (id) => api.get(`/bookings/${id}`),
  getAvailableSlots: (packageId, date) =>
    api.get('/bookings/available-slots', { params: { packageId, date } }),
  getCustomSlots: (durationMinutes, date) =>
    api.get('/bookings/available-slots', { params: { durationMinutes, date } }),
  create: (data) => api.post('/bookings', data),
  getCustomParts: () => api.get('/bookings/custom/parts'),
  quoteCustom: (data) => api.post('/bookings/custom/quote', data),
  createCustom: (data) => api.post('/bookings/custom', data),
  getNeedingAttention: () => api.get('/bookings/needs-attention'),
  getReassignOptions: (id) => api.get(`/bookings/${id}/reassign-options`),
  reassign: (id, employeeId) => api.patch(`/bookings/${id}/employee`, { employeeId }),
  getRescheduleSlots: (id, date) => api.get(`/bookings/${id}/reschedule-slots`, { params: { date } }),
  reschedule: (id, data) => api.put(`/bookings/${id}`, data),
  updateStatus: (id, status) => api.patch(`/bookings/${id}/status`, { status }),
  cancel: (id) => api.delete(`/bookings/${id}`),
};

export const inventoryApi = {
  getAll: (params) => api.get('/inventory', { params }),
  getAlerts: () => api.get('/inventory/alerts'),
  getUnits: () => api.get('/inventory/units'),
  restock: (id, quantity) => api.post(`/inventory/${id}/restock`, { quantity }),
  getById: (id) => api.get(`/inventory/${id}`),
  create: (data) => api.post('/inventory', data),
  update: (id, data) => api.put(`/inventory/${id}`, data),
  delete: (id) => api.delete(`/inventory/${id}`),
};

export const reviewsApi = {
  getByEmployee: (employeeId) => api.get(`/reviews/employee/${employeeId}`),
  getByBooking: (bookingId) => api.get(`/reviews/booking/${bookingId}`),
  create: (data) => api.post('/reviews', data),
  delete: (id) => api.delete(`/reviews/${id}`),
};

export const scheduleApi = {
  getAllTemplates: () => api.get('/schedule/templates'),
  getTemplatesByEmployee: (empId) => api.get(`/schedule/templates/employee/${empId}`),
  createTemplate: (data) => api.post('/schedule/templates', data),
  updateTemplate: (id, data) => api.put(`/schedule/templates/${id}`, data),
  deleteTemplate: (id) => api.delete(`/schedule/templates/${id}`),
  getAllLeaves: (status) => api.get('/schedule/leaves', { params: status ? { status } : {} }),
  getLeavesByEmployee: (empId) => api.get(`/schedule/leaves/employee/${empId}`),
  createLeave: (data) => api.post('/schedule/leaves', data),
  approveLeave: (id, note) => api.post(`/schedule/leaves/${id}/approve`, { note }),
  rejectLeave: (id, note) => api.post(`/schedule/leaves/${id}/reject`, { note }),
  deleteLeave: (id) => api.delete(`/schedule/leaves/${id}`),
  getOverview: (empId) => api.get(`/schedule/employee/${empId}/overview`),
  // Employee
  getMy: () => api.get('/schedule/my'),
  getLeaveConflicts: (startDate, endDate) => api.get('/schedule/my/leave-conflicts', { params: { startDate, endDate } }),
  requestLeave: (data) => api.post('/schedule/my/leave-requests', data),
  withdrawLeave: (id) => api.delete(`/schedule/my/leave-requests/${id}`),
};


export const notificationsApi = {
  list: (take = 30) => api.get('/notifications', { params: { take } }),
  unreadCount: () => api.get('/notifications/unread-count'),
  markRead: (id) => api.post(`/notifications/${id}/read`),
  markAllRead: () => api.post('/notifications/read-all'),
};

export const settingsApi = {
  get: () => api.get('/settings'),
};

export const dashboardApi = {
  getAdmin: () => api.get('/dashboard/admin'),
};

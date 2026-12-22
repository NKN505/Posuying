mergeInto(LibraryManager.library, {
  // Minutos que la hora local va por delante de UTC (en Espana 60 en invierno y 120 en verano)
  PosuyingMinutosUtc: function () {
    return -new Date().getTimezoneOffset();
  }
});

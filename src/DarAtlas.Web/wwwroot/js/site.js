function fmt(d) {
  return d.getFullYear() + "-" + String(d.getMonth() + 1).padStart(2, "0") + "-" + String(d.getDate()).padStart(2, "0");
}

// Keep the departure date after the arrival date in every search form.
document.querySelectorAll("form").forEach(function (form) {
  var arrival = form.querySelector("[data-arrival]");
  var departure = form.querySelector("[data-departure]");
  if (!arrival || !departure) return;

  arrival.addEventListener("change", function () {
    if (!arrival.value) return;
    var next = new Date(arrival.value + "T00:00:00");
    next.setDate(next.getDate() + 1);
    var min = fmt(next);
    departure.min = min;
    if (!departure.value || departure.value <= arrival.value) {
      next.setDate(next.getDate() + 2);
      departure.value = fmt(next);
    }
  });
});

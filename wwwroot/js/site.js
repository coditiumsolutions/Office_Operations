// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

document.addEventListener("DOMContentLoaded", function () {
  document.querySelectorAll("tr.clickable-row[data-detail-url]").forEach(function (row) {
    row.addEventListener("dblclick", function (event) {
      if (event.target.closest("a, button, input, select, textarea, .row-actions")) {
        return;
      }

      var url = row.getAttribute("data-detail-url");
      if (url) {
        window.location.href = url;
      }
    });
  });
});

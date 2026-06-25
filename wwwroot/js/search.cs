// Live search with debounce
$(document).ready(function() {
    // Auto-submit search forms
    $('.search-input').on('keyup', function() {
        clearTimeout($(this).data('timer'));
        $(this).data('timer', setTimeout(() => {
            $(this).closest('form').submit();
         }, 500));
    });

    // Filter dropdown auto-submit
    $('.filter-select').on('change', function() {
        $(this).closest('form').submit();
    });

    // Clear search button
    $('.clear-search').on('click', function() {
        $(this).closest('form').find('input').val('');
        $(this).closest('form').submit();
    });
});

// Export table to CSV
function exportToCSV(tableId, filename)
{
    const table = document.getElementById(tableId);
    let csv = [];

    // Get headers
    const headers = table.querySelectorAll('thead th');
    let headerRow = [];
    headers.forEach(header => {
        headerRow.push(header.textContent.trim());
    });
    csv.push(headerRow.join(','));

    // Get rows
    const rows = table.querySelectorAll('tbody tr');
    rows.forEach(row => {
        const cells = row.querySelectorAll('td');
        let rowData = [];
        cells.forEach(cell => {
            rowData.push('"' + cell.textContent.trim() + '"');
        });
        csv.push(rowData.join(','));
    });

    // Download
    const blob = new Blob([csv.join('\n')], { type: 'text/csv' });
const url = window.URL.createObjectURL(blob);
const a = document.createElement('a');
a.href = url;
a.download = filename || 'export.csv';
a.click();
window.URL.revokeObjectURL(url);
}
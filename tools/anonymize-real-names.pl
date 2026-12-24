#!/usr/bin/perl
# Replaces the real names in the RealNames/*.tsv test files with made-up words of the same length and capitals.
# Words the parser reacts to (string literals in src/MediaRenamer.Core/Parsing) and short words are kept.
# Same word in, same word out, so a folder and the file in it still match. Hashes and TMDB ids get random values.
# Usage: perl tools/anonymize-real-names.pl . tests/MediaRenamer.Core.Tests/Parsing/RealNames/new.tsv   (rewrites in place)
# Run it on new lines only: the made-up words differ from run to run only if the parser's words change.
use strict;
use warnings;
use utf8;
use Digest::MD5 qw(md5);
use open qw(:std :encoding(UTF-8));

my ($root, @files) = @ARGV;
my %keep = map { $_ => 1 } qw(media tvshows animes movies torrents season episode specials special extras);

# Letter runs inside the parser's string literals.
for my $source (glob("$root/src/MediaRenamer.Core/Parsing/*.cs")) {
    open my $in, '<', $source or die "$source: $!";
    my $code = join '', grep { !/^\s*\/\// } <$in>; # Not comments: their examples are real titles.
    while ($code =~ /"((?:[^"\\\n]|\\.|"")*)"/g) {
        my $literal = $1;
        $keep{lc $1} = 1 while $literal =~ /(\p{L}+)/g;
    }
}

my %map;
my %used;
my $salt = 0;
my @consonants = split //, 'bdfgklmnprstvz';
my @vowels = split //, 'aeiou';

sub fake_word {
    my ($word) = @_;
    my $key = lc $word;
    return $word if length($word) <= 2 || $keep{$key};
    unless (exists $map{$key}) {
        my $attempt = 0;
        my $made;
        do {
            my @bytes = unpack 'C*', md5("$key#$attempt");
            $made = '';
            my $i = 0;
            while (length($made) < length($word)) {
                my $b = $bytes[$i++ % @bytes] + $i;
                $made .= (length($made) % 2 == 0) ? $consonants[$b % @consonants] : $vowels[$b % @vowels];
            }
            $attempt++;
        } while ($keep{$made} || $used{$made});
        $used{$made} = 1;
        $map{$key} = $made;
    }

    # Copy the capitals of the original, letter by letter.
    my @out = split //, $map{$key};
    my @in = split //, $word;
    for my $i (0 .. $#out) {
        $out[$i] = uc $out[$i] if $in[$i] =~ /\p{Lu}/;
    }
    return join '', @out;
}

sub random_like {
    my ($value, $alphabet, $seed) = @_;
    my @bytes = unpack 'C*', md5("$seed#$value");
    return join '', map { substr($alphabet, $bytes[$_ % @bytes] % length($alphabet), 1) } 0 .. length($value) - 1;
}

sub rewrite {
    my ($text) = @_;
    $text =~ s/\[([0-9A-F]{8})\]/'[' . random_like($1, '0123456789ABCDEF', 'crc') . ']'/ge;
    $text =~ s/tmdbid-(\d+)/'tmdbid-' . random_like($1, '123456789', 'tmdb')/ge;
    # Letter runs not inside a hash just made (those are digits and A-F only, kept as they are).
    $text =~ s/(?<![0-9A-F])(\p{L}+)/fake_word($1)/ge;
    return $text;
}

for my $file (@files) {
    open my $in, '<', $file or die "$file: $!";
    my @lines = <$in>;
    close $in;
    for my $line (@lines) {
        next if $line =~ /^#/ || $line =~ /^\s*$/;
        my $end = $line =~ s/(\r?\n)$// ? $1 : '';
        my @columns = split /\t/, $line, -1;
        my ($path, $extension) = $columns[0] =~ /^(.*?)(\.[A-Za-z0-9]{2,4})?$/;
        $columns[0] = rewrite($path) . ($extension // '');
        $columns[2] = rewrite($columns[2]) if defined $columns[2];
        $line = join("\t", @columns) . $end;
    }
    open my $out, '>', $file or die "$file: $!";
    print $out @lines;
    close $out;
}

printf "kept %d parser words, made up %d words\n", scalar(keys %keep), scalar(keys %map);
